using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Tests.Infrastructure;

/// <summary>Base class for HTTP feature tests: a clean database and fresh fakes before every test.</summary>
public abstract class ApiTest(ShipyardApp app) : IAsyncLifetime
{
    protected ShipyardApp App { get; } = app;

    protected Factories Make { get; } = new(app);

    protected ApiClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await App.ResetAsync();
        Client = App.CreateApiClient();
    }

    public ValueTask DisposeAsync()
    {
        Client.Http.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected Task<ApiClient> ActingAsAsync(Shipyard.Api.Domain.User user) => App.CreateApiClient().ActingAsAsync(user);

    /// <summary>Query the database in a fresh scope (Laravel: assertDatabaseHas / Model::find).</summary>
    protected async Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await query(db);
    }

    protected Task<bool> DbHasAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>> predicate) where T : class =>
        DbAsync(db => db.Set<T>().AnyAsync(predicate));

    /// <summary>Runs a service from the container in its own scope (jobs, listeners, commands).</summary>
    protected async Task<TResult> WithServiceAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
