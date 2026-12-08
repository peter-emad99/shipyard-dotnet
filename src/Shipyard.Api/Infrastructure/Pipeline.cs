using Hangfire;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Jobs;
using Shipyard.Api.Infrastructure.Persistence;
using Shipyard.Api.Infrastructure.Realtime;

namespace Shipyard.Api.Infrastructure;

/// <summary>The middleware pipeline and endpoint map (Laravel: bootstrap/app.php withMiddleware + routes).</summary>
public static class Pipeline
{
    /// <summary>
    /// True while `dotnet build` runs the app to write web/openapi/shipyard.json. The app is built but never started,
    /// so anything that touches Postgres on boot has to be skipped.
    /// </summary>
    public static bool IsGeneratingOpenApiDocument =>
        System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

    /// <summary>Build-time tooling (OpenAPI generation or `dotnet ef`) is running the app: don't touch the database.</summary>
    public static bool IsBuildTool => IsGeneratingOpenApiDocument || EF.IsDesignTime;

    public static async Task<WebApplication> UseShipyardApiAsync(this WebApplication app)
    {
        if (app.Configuration.GetValue("Database:MigrateOnStartup", false) && !IsBuildTool)
        {
            // Development convenience (Laravel: `php artisan migrate --seed` on boot). Production runs `dotnet run -- migrate`.
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        app.UseForwardedHeaders();
        // Outermost so it logs the final status code (a handled ValidationException is a 422, not a 500).
        app.UseSerilogRequestLogging();
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseMiddleware<AntiforgeryMiddleware>();

        app.MapOpenApi("/openapi/{documentName}.json");
        app.MapScalarApiReference("/scalar", o => o.WithTitle("Shipyard API").AddDocument("v1"));

        app.MapDefaultEndpoints();
        app.MapGet("/up", () => Results.Ok(new { status = "up" })).ExcludeFromDescription();
        app.MapHub<RealtimeHub>(RealtimeHub.Path);

        if (app.Configuration.GetValue(JobsOptions.Section + ":Enabled", true))
        {
            app.MapHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = [new AllowAuthorizedEndpointFilter()],
                DashboardTitle = "Shipyard jobs",
            }).RequireAuthorization(Policies.Admin);

            if (!IsBuildTool)
            {
                RecurringSchedule.Register(app.Services);
            }
        }

        Features.FeatureModules.MapFeatureEndpoints(app);

        // Production: the API also serves the built Angular app (copied into wwwroot by the Dockerfile).
        app.UseStaticFiles();
        app.MapFallbackToFile("index.html").ExcludeFromDescription();

        return app;
    }
}
