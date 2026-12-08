using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon.S3;
using FluentValidation;
using Hangfire;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Events;
using Shipyard.Api.Infrastructure.FeatureFlags;
using Shipyard.Api.Infrastructure.Jobs;
using Shipyard.Api.Infrastructure.Mail;
using Shipyard.Api.Infrastructure.Notifications;
using Shipyard.Api.Infrastructure.Persistence;
using Shipyard.Api.Infrastructure.Persistence.Seeding;
using Shipyard.Api.Infrastructure.Realtime;
using Shipyard.Api.Infrastructure.Storage;

namespace Shipyard.Api.Infrastructure;

/// <summary>
/// All service registrations in one place (Laravel: the register() methods of your service providers).
/// Lifetimes: Singleton = one per app, Scoped = one per HTTP request / job, Transient = new every time.
/// </summary>
public static class ServiceRegistration
{
    public static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public static WebApplicationBuilder AddShipyardApi(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var config = builder.Configuration;

        builder.AddServiceDefaults();

        services.Configure<AppOptions>(config.GetSection(AppOptions.Section));
        services.Configure<MailOptions>(config.GetSection(MailOptions.Section));
        services.Configure<StorageOptions>(config.GetSection(StorageOptions.Section));
        services.Configure<WebhookOptions>(config.GetSection(WebhookOptions.Section));
        services.PostConfigure<MailOptions>(o =>
        {
            // Aspire hands us Mailpit as "Endpoint=smtp://host:port".
            if (string.IsNullOrEmpty(o.Smtp) && config.GetConnectionString("mailpit") is { } cs)
            {
                o.Smtp = cs.Split(';').Select(p => p.Split('=', 2)).FirstOrDefault(p => p[0].Equals("Endpoint", StringComparison.OrdinalIgnoreCase))?[1] ?? cs;
            }
        });

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            // One snake_case trace id on every error body, matching the rest of the JSON.
            ctx.ProblemDetails.Extensions.Remove("traceId");
            ctx.ProblemDetails.Extensions["trace_id"] = System.Diagnostics.Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        });
        services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        services.ConfigureHttpJsonOptions(o => Configure(o.SerializerOptions));

        AddDatabase(builder);
        AddIdentity(services, config);
        AddCaching(builder);
        AddStorage(services, config);

        // Mail, notifications, realtime.
        services.AddScoped<MailRenderer>();
        services.AddScoped<MailTransport>();
        services.AddScoped<IMailer, SmtpMailer>();
        services.AddScoped<INotifier, Notifier>();
        services.AddSingleton<PresenceTracker>();
        services.AddSingleton<IBroadcaster, SignalRBroadcaster>();
        services.AddSignalR().AddJsonProtocol(o => Configure(o.PayloadSerializerOptions));

        // Domain events (Laravel: EventServiceProvider). Listeners are registered by each feature module.
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // Feature flags: Microsoft.FeatureManagement + our DB-backed filter.
        services.AddScoped<FeatureStore>();
        services.AddSingleton<IFeatureDefinitionProvider, ShipyardFeatureDefinitions>();
        services.AddFeatureManagement().AddFeatureFilter<ShipyardFeatureFilter>();

        // Jobs (Hangfire) — the fake client keeps tests and CLI mode free of a queue server.
        services.AddShipyardJobs(config);
        if (!config.GetValue(JobsOptions.Section + ":Enabled", true))
        {
            services.AddSingleton<FakeBackgroundJobClient>();
            services.AddSingleton<IBackgroundJobClient>(sp => sp.GetRequiredService<FakeBackgroundJobClient>());
            services.AddSingleton<IRecurringJobManager, NullRecurringJobManager>();
            services.AddSingleton<IQueueStats, NoQueueStats>();
        }

        services.AddValidatorsFromAssemblyContaining<Program>(ServiceLifetime.Scoped, includeInternalTypes: true);
        ValidationExtensions.ConfigureFluentValidationDefaults();

        services.AddShipyardRateLimiting();
        services.AddScoped<AppUrls>();
        services.AddScoped<SecretProtector>();
        services.AddScoped<Features.Identity.EmailVerification.Sender>();

        services.AddOpenApi("v1", o => o.AddShipyardOpenApi());

        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });

        services.AddScoped<Cli.UserCommands>();
        services.AddScoped<Cli.OverdueTasksCommand>();
        Features.FeatureModules.AddFeatureServices(services);

        return builder;
    }

    public static void Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.DictionaryKeyPolicy = null;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        // Numbers are numbers (the Web defaults also accept "5", which makes OpenAPI type them as number | string).
        options.NumberHandling = JsonNumberHandling.Strict;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        return options;
    }

    private static void AddDatabase(WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var seed = config.GetValue("Database:SeedDemoData", false);

        // Plain AddDbContext (not pooled) because AppDbContext takes extra constructor services;
        // Aspire's Enrich* call then adds retries, health checks and tracing on top.
        builder.Services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(config.GetConnectionString("shipyard"), npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
                .UseSnakeCaseNamingConvention();

            if (seed)
            {
                // EF Core 9+ seeding hook: runs after Migrate() (Laravel: php artisan migrate --seed).
                options.UseAsyncSeeding(async (context, _, ct) => await DatabaseSeeder.SeedAsync((AppDbContext)context, TimeProvider.System, ct));
                options.UseSeeding((context, _) => DatabaseSeeder.SeedAsync((AppDbContext)context, TimeProvider.System, default).GetAwaiter().GetResult());
            }
        });

        if (config.GetValue("Database:Enrich", true))
        {
            builder.EnrichNpgsqlDbContext<AppDbContext>(s => s.DisableRetry = true);
        }

        // Keys that encrypt cookies and tokens live in Postgres so every instance (and restart) can read them.
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName("Shipyard");
        if (!Pipeline.IsGeneratingOpenApiDocument)
        {
            dataProtection.PersistKeysToDbContext<AppDbContext>();
        }
    }

    private static void AddIdentity(IServiceCollection services, IConfiguration config)
    {
        services.AddIdentityCore<User>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.SignIn.RequireConfirmedEmail = false;
            })
            .AddSignInManager()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // How often other cookies re-check the security stamp ("log out other devices").
        services.Configure<SecurityStampValidatorOptions>(o =>
            o.ValidationInterval = config.GetValue("Auth:SecurityStampInterval", TimeSpan.FromMinutes(1)));

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies(cookies => cookies.ApplicationCookie?.Configure(o =>
            {
                o.Cookie.Name = "shipyard_session";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromDays(14);
                o.SlidingExpiration = true;
                // An API answers 401/403; the SPA decides where to send the user. Modify the existing events object:
                // replacing it would drop Identity's OnValidatePrincipal (the security-stamp check behind
                // "log out other sessions").
                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            }));
        services.AddAuthentication()
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(ApiTokens.Scheme, null);

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Session, p => p
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
                .RequireAuthenticatedUser())
            .AddPolicy(Policies.Verified, p => p
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new VerifiedEmailRequirement()))
            .AddPolicy(Policies.Admin, p => p
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new VerifiedEmailRequirement(), new AdminRequirement()))
            .AddPolicy(Policies.ApiAccess, p => p
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, ApiTokens.Scheme)
                .RequireAuthenticatedUser());

        services.AddScoped<IAuthorizationHandler, VerifiedEmailHandler>();
        services.AddScoped<IAuthorizationHandler, AdminHandler>();
        services.AddScoped<IAuthorizationHandler, ProjectAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, TaskAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, CommentAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, AuthorizationResultHandler>();
        services.AddScoped<Membership>();
        services.AddScoped<Gate>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<LoginThrottle>();
        services.AddAntiforgery(o =>
        {
            o.HeaderName = AntiforgeryMiddleware.HeaderName;
            o.Cookie.Name = "shipyard_antiforgery";
            o.Cookie.SameSite = SameSiteMode.Lax;
        });
    }

    private static void AddCaching(WebApplicationBuilder builder)
    {
        if (builder.Configuration.GetValue("Cache:Driver", "redis") == "redis")
        {
            // Redis as the shared (L2) cache: used by HybridCache, export progress and the login throttle.
            builder.AddRedisDistributedCache("redis");
        }
        else
        {
            builder.Services.AddDistributedMemoryCache();
        }

        // HybridCache = in-process L1 + distributed L2 with stampede protection (Laravel: Cache::remember / flexible).
        builder.Services.AddHybridCache(o => o.DefaultEntryOptions = new Microsoft.Extensions.Caching.Hybrid.HybridCacheEntryOptions
        {
            Expiration = TimeSpan.FromMinutes(10),
            LocalCacheExpiration = TimeSpan.FromMinutes(1),
        });
    }

    private static void AddStorage(IServiceCollection services, IConfiguration config)
    {
        var driver = config.GetValue("Storage:Driver", "local");
        if (driver == "memory")
        {
            services.AddSingleton<InMemoryFileStorage>();
            services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<InMemoryFileStorage>());
            return;
        }

        if (driver == "local")
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
            return;
        }

        services.AddSingleton<IAmazonS3>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<StorageOptions>>().Value;
            return new AmazonS3Client(o.AccessKey, o.SecretKey, new AmazonS3Config
            {
                ServiceURL = o.ServiceUrl,
                ForcePathStyle = true,
                AuthenticationRegion = "us-east-1",
            });
        });
        services.AddSingleton<IFileStorage, S3FileStorage>();
    }
}

public sealed class WebhookOptions
{
    public const string Section = "Webhooks";

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    public string UserAgent { get; set; } = "Shipyard-Webhooks/1.0";
}
