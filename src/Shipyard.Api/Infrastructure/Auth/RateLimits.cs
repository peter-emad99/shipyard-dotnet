using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// Named rate-limit policies (Laravel: ThrottleRequests middleware, e.g. throttle:10,1).
/// Partitioned by user when signed in, otherwise by IP. Limits live in memory per instance.
/// </summary>
public static class RateLimits
{
    public const string Register = "register";
    public const string PasswordReset = "password-reset";
    public const string Verification = "verification";
    public const string ApiToken = "api-token";
    public const string Exports = "exports";
    public const string Comments = "comments";
    public const string Api = "api";

    public static IServiceCollection AddShipyardRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max((int)Math.Ceiling(retryAfter.TotalSeconds), 1)
                    : 60;
                context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    title = "Too Many Attempts.",
                    status = 429,
                    detail = $"Too many requests. Please try again in {seconds} seconds.",
                    retry_after = seconds,
                }, ct);
            };

            AddPerMinute(options, Register, 10);
            AddPerMinute(options, PasswordReset, 3);
            AddPerMinute(options, Verification, 6);
            AddPerMinute(options, ApiToken, 5);
            AddPerMinute(options, Exports, 2);
            AddPerMinute(options, Comments, 10);
            AddPerMinute(options, Api, 60);
        });

        return services;
    }

    private static void AddPerMinute(RateLimiterOptions options, string name, int permits) =>
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            $"{name}:{PartitionKey(context)}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    private static string PartitionKey(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id
            ? "user:" + id
            : "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
}
