using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Tests.Infrastructure;

/// <summary>Model factories (Laravel: database/factories). Rows are written straight through the DbContext.</summary>
public sealed class Factories(ShipyardApp app)
{
    public const string Password = "password";

    // Hashing is deliberately slow; one hash (with its own salt) can be shared by every test user.
    private static readonly Lazy<string> PasswordHash = new(() => new PasswordHasher<User>().HashPassword(new User(), Password));
    private static int _sequence;

    public async Task<User> UserAsync(Action<User>? configure = null)
    {
        var n = Interlocked.Increment(ref _sequence);
        var email = $"user{n}@example.com";
        var user = new User
        {
            Name = $"Test User {n}",
            Email = email,
            UserName = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString("N"),
            PasswordHash = PasswordHash.Value,
        };
        user.MarkEmailVerified(app.Clock.GetUtcNow());
        configure?.Invoke(user);
        if (user.Email != email)
        {
            user.UserName = user.Email;
            user.NormalizedEmail = user.NormalizedUserName = user.Email!.ToUpperInvariant();
        }

        return await SaveAsync(user);
    }

    public Task<User> UnverifiedUserAsync(Action<User>? configure = null) => UserAsync(u =>
    {
        u.EmailVerifiedAt = null;
        u.EmailConfirmed = false;
        configure?.Invoke(u);
    });

    public Task<User> AdminAsync() => UserAsync(u => u.IsAdmin = true);

    public async Task<T> SaveAsync<T>(T entity) where T : class
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
        return entity;
    }
}
