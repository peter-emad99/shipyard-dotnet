using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using Shipyard.Api.Common;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Infrastructure.FeatureFlags;

public static class FeatureNames
{
    public const string KanbanBoard = "kanban_board";
    public const string DashboardInsights = "dashboard_insights";
    public const string MaintenanceBanner = "maintenance_banner";

    public static readonly IReadOnlyList<string> All = [KanbanBoard, DashboardInsights, MaintenanceBanner];

    public static bool IsGlobal(string name) => name == MaintenanceBanner;
}

/// <summary>The user a per-user flag is evaluated for (passed as the FeatureManagement "context").</summary>
public sealed record FeatureScope(long UserId, bool IsAdmin, bool IsVerified)
{
    public static FeatureScope Of(User user) => new(user.Id, user.IsAdmin, user.IsVerified);

    public string Key => "User|" + UserId.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Stored flag values in the "features" table, Laravel Pennant style:
/// a per-user value wins, then an "everyone" override, then the definition's resolver (stored if it's a lottery).
/// </summary>
public sealed class FeatureStore(AppDbContext db, TimeProvider clock)
{
    public const string GlobalScope = "__global";
    public const string EveryoneScope = "__everyone";

    public async Task<bool> IsActiveAsync(string name, FeatureScope? scope, CancellationToken ct = default)
    {
        if (FeatureNames.IsGlobal(name))
        {
            return await StoredAsync(name, GlobalScope, ct) ?? false;
        }

        if (scope is null)
        {
            return await StoredAsync(name, EveryoneScope, ct) ?? false;
        }

        var stored = await StoredAsync(name, scope.Key, ct) ?? await StoredAsync(name, EveryoneScope, ct);
        if (stored is not null)
        {
            return stored.Value;
        }

        switch (name)
        {
            case FeatureNames.KanbanBoard:
                // Admins always, everyone else wins a 1-in-2 lottery once; the result is stored so it stays stable.
                var value = scope.IsAdmin || Random.Shared.Next(2) == 0;
                await SetAsync(name, scope.Key, value, ct);
                return value;
            case FeatureNames.DashboardInsights:
                // Evaluated every time (not stored) so it turns on the moment the user verifies their email.
                return scope.IsVerified;
            default:
                return false;
        }
    }

    public async Task<Dictionary<string, bool>> AllForAsync(FeatureScope? scope, CancellationToken ct = default)
    {
        var values = new Dictionary<string, bool>();
        foreach (var name in FeatureNames.All)
        {
            values[name] = await IsActiveAsync(name, scope, ct);
        }

        return values;
    }

    /// <summary>What "everyone" currently has: the global value or the everyone override (null = per-user default).</summary>
    public async Task<Dictionary<string, bool?>> EveryoneAsync(CancellationToken ct = default)
    {
        var values = new Dictionary<string, bool?>();
        foreach (var name in FeatureNames.All)
        {
            values[name] = FeatureNames.IsGlobal(name)
                ? await StoredAsync(name, GlobalScope, ct) ?? false
                : await StoredAsync(name, EveryoneScope, ct);
        }

        return values;
    }

    public Task SetForUserAsync(string name, FeatureScope scope, bool value, CancellationToken ct = default) =>
        SetAsync(name, scope.Key, value, ct);

    public Task SetGlobalAsync(string name, bool value, CancellationToken ct = default) => SetAsync(name, GlobalScope, value, ct);

    /// <summary>Activate/deactivate for everyone: drop per-user values and store one override (Pennant: activateForEveryone).</summary>
    public async Task SetForEveryoneAsync(string name, bool value, CancellationToken ct = default)
    {
        await db.FeatureValues.Where(f => f.Name == name && f.Scope.StartsWith("User|")).ExecuteDeleteAsync(ct);
        await SetAsync(name, EveryoneScope, value, ct);
    }

    private Task<bool?> StoredAsync(string name, string scope, CancellationToken ct) =>
        db.FeatureValues.AsNoTracking()
            .Where(f => f.Name == name && f.Scope == scope)
            .Select(f => (bool?)f.Value)
            .FirstOrDefaultAsync(ct);

    private async Task SetAsync(string name, string scope, bool value, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        // Upsert in one statement so two concurrent first checks can't collide on the primary key.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            insert into features (name, scope, value, created_at, updated_at)
            values ({name}, {scope}, {value}, {now}, {now})
            on conflict (name, scope) do update set value = excluded.value, updated_at = excluded.updated_at
            """, ct);
    }
}

/// <summary>
/// Bridges Microsoft.FeatureManagement to <see cref="FeatureStore"/>: every Shipyard flag is decided by this filter
/// for the signed-in user of the current request (Laravel: Feature::active('kanban_board')).
/// </summary>
[FilterAlias(Alias)]
public sealed class ShipyardFeatureFilter(IHttpContextAccessor accessor, IServiceScopeFactory scopes) : IFeatureFilter
{
    public const string Alias = "Shipyard";

    public async Task<bool> EvaluateAsync(FeatureFilterEvaluationContext context)
    {
        var http = accessor.HttpContext;
        if (http is null)
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<FeatureStore>().IsActiveAsync(context.FeatureName, null);
        }

        FeatureScope? featureScope = null;
        if (long.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            var user = await http.RequestServices.GetRequiredService<AppDbContext>().Users.FindAsync([userId], http.RequestAborted);
            featureScope = user is null ? null : FeatureScope.Of(user);
        }

        return await http.RequestServices.GetRequiredService<FeatureStore>().IsActiveAsync(context.FeatureName, featureScope, http.RequestAborted);
    }
}

/// <summary>
/// Declares the flags in code instead of appsettings (Laravel: Feature::define in a service provider), each one
/// delegating to <see cref="ShipyardFeatureFilter"/>.
/// </summary>
public sealed class ShipyardFeatureDefinitions : IFeatureDefinitionProvider
{
    private static readonly IConfiguration NoParameters = new ConfigurationBuilder().Build();

    public Task<FeatureDefinition> GetFeatureDefinitionAsync(string featureName) => Task.FromResult(Define(featureName));

    public async IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync()
    {
        foreach (var name in FeatureNames.All)
        {
            yield return Define(name);
        }

        await Task.CompletedTask;
    }

    private static FeatureDefinition Define(string name) => new()
    {
        Name = name,
        EnabledFor = FeatureNames.All.Contains(name)
            ? [new FeatureFilterConfiguration { Name = ShipyardFeatureFilter.Alias, Parameters = NoParameters }]
            : [],
    };
}

public static class FeatureGateExtensions
{
    /// <summary>
    /// Only runs the endpoint when the flag is on for the current user (Microsoft.FeatureManagement's [FeatureGate],
    /// for Minimal APIs). Otherwise 403 with <paramref name="message"/>.
    /// </summary>
    public static RouteHandlerBuilder RequireFeature(this RouteHandlerBuilder builder, string feature, string message) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var features = context.HttpContext.RequestServices.GetRequiredService<IVariantFeatureManager>();
            if (!await features.IsEnabledAsync(feature, context.HttpContext.RequestAborted))
            {
                throw new ForbiddenException(message) { Code = "feature_disabled" };
            }

            return await next(context);
        });
}
