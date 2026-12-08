using Hangfire;

namespace Shipyard.Api.Infrastructure.Jobs;

/// <summary>The cron schedule (Laravel: routes/console.php / app/Console/Kernel schedule()).</summary>
public static class RecurringSchedule
{
    public static void Register(IServiceProvider services)
    {
        var recurring = services.GetRequiredService<IRecurringJobManager>();
        _ = recurring;
    }
}
