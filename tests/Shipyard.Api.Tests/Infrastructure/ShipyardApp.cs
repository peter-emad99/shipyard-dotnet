using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Shipyard.Api.Infrastructure.Jobs;
using Shipyard.Api.Infrastructure.Mail;
using Shipyard.Api.Infrastructure.Realtime;
using Shipyard.Api.Infrastructure.Storage;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Shipyard.Api.Tests.Infrastructure.ShipyardApp))]

namespace Shipyard.Api.Tests.Infrastructure;

/// <summary>
/// One API instance + one real Postgres (in Docker) for the whole test run (Laravel: the TestCase + RefreshDatabase).
/// Each test starts from empty tables thanks to Respawn, which deletes rows instead of re-running migrations.
/// Mail, the clock, the queue, storage and broadcasting are swapped for in-memory fakes.
/// </summary>
public sealed class ShipyardApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private Respawner? _respawner;

    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public FakeMailer Mail { get; } = new();

    public RecordingBroadcaster Broadcasts { get; } = new();

    public FakeBackgroundJobClient Jobs => Services.GetRequiredService<FakeBackgroundJobClient>();

    public InMemoryFileStorage Storage => Services.GetRequiredService<InMemoryFileStorage>();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        _ = Services; // boots the host, which applies the migrations

        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = [new Table("__ef_migrations_history"), new Table("data_protection_keys")],
        });
    }

    /// <summary>Empty every table and reset all fakes (called before each test).</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
        Mail.Clear();
        Broadcasts.Clear();
        Jobs.Clear();
        Storage.Clear();
        if (DateTimeOffset.UtcNow > Clock.GetUtcNow())
        {
            Clock.SetUtcNow(DateTimeOffset.UtcNow);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting values are visible while Program.cs is still registering services.
        builder.UseSetting("ConnectionStrings:shipyard", _postgres.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "false");
        builder.UseSetting("Database:Enrich", "false");
        builder.UseSetting("Cache:Driver", "memory");
        builder.UseSetting("Storage:Driver", "memory");
        builder.UseSetting("Jobs:Enabled", "false");
        builder.UseSetting("Auth:SecurityStampInterval", "00:00:00");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IMailer>();
            services.AddSingleton<IMailer>(Mail);
            services.RemoveAll<IBroadcaster>();
            services.AddSingleton<IBroadcaster>(Broadcasts);
        });
    }

    public ApiClient CreateApiClient() => new(this);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
