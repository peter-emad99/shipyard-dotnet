using Hangfire;
using Hangfire.Common;
using Hangfire.Dashboard;
using Hangfire.PostgreSql;
using Hangfire.Server;
using Hangfire.States;
using Hangfire.Storage;

namespace Shipyard.Api.Infrastructure.Jobs;

public sealed class JobsOptions
{
    public const string Section = "Jobs";

    /// <summary>False in tests and CLI mode: no Hangfire storage or server, jobs are recorded by a fake client.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Run the worker in this process (Laravel: `php artisan queue:work` + `schedule:work`).</summary>
    public bool RunServer { get; set; } = true;
}

/// <summary>Queue sizes for the dashboard pulse (Laravel: Queue::size).</summary>
public interface IQueueStats
{
    (long Pending, long Running)? Sizes();
}

public sealed class HangfireQueueStats : IQueueStats
{
    public (long Pending, long Running)? Sizes()
    {
        try
        {
            var monitor = JobStorage.Current.GetMonitoringApi();
            var stats = monitor.GetStatistics();
            return (stats.Enqueued + stats.Scheduled, stats.Processing);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}

public static class HangfireSetup
{
    public static readonly string[] Queues = ["default", "mail", "exports", "webhooks"];

    public static IServiceCollection AddShipyardJobs(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(JobsOptions.Section).Get<JobsOptions>() ?? new JobsOptions();
        services.Configure<JobsOptions>(configuration.GetSection(JobsOptions.Section));

        if (!options.Enabled)
        {
            return services;
        }

        var connectionString = configuration.GetConnectionString("shipyard");
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(storage => storage.UseNpgsqlConnection(connectionString), new PostgreSqlStorageOptions
            {
                SchemaName = "hangfire",
                PrepareSchemaIfNecessary = true,
            })
            .UseFilter(new SlowJobFilter()));

        if (options.RunServer)
        {
            services.AddHangfireServer(server =>
            {
                server.Queues = Queues;
                server.WorkerCount = Math.Max(Environment.ProcessorCount, 4);
            });
        }

        services.AddSingleton<IQueueStats, HangfireQueueStats>();
        return services;
    }
}

/// <summary>Logs jobs that take longer than 5 seconds (reference listener: warnAboutSlowJobs on JobProcessed).</summary>
public sealed class SlowJobFilter : JobFilterAttribute, IServerFilter
{
    private const string StartedKey = "shipyard.started";
    private static readonly TimeSpan Threshold = TimeSpan.FromSeconds(5);

    public void OnPerforming(PerformingContext context) => context.Items[StartedKey] = System.Diagnostics.Stopwatch.GetTimestamp();

    public void OnPerformed(PerformedContext context)
    {
        if (context.Items.TryGetValue(StartedKey, out var started) && started is long ts)
        {
            var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(ts);
            if (elapsed > Threshold)
            {
                Serilog.Log.Warning("Slow queued job {Job} took {Duration}", context.BackgroundJob.Job.ToString(), elapsed);
            }
        }
    }
}

/// <summary>Lets the dashboard through; access is enforced by the endpoint's admin policy instead.</summary>
public sealed class AllowAuthorizedEndpointFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => true;
}

/// <summary>Captures enqueued jobs in tests so they can be asserted on or run inline (Laravel: Queue::fake()).</summary>
public sealed class FakeBackgroundJobClient : IBackgroundJobClient
{
    private readonly List<(Job Job, IState State)> _jobs = [];

    public IReadOnlyList<Job> Jobs
    {
        get
        {
            lock (_jobs)
            {
                return _jobs.Select(j => j.Job).ToList();
            }
        }
    }

    public IReadOnlyList<(Job Job, IState State)> Entries
    {
        get
        {
            lock (_jobs)
            {
                return _jobs.ToList();
            }
        }
    }

    public string Create(Job job, IState state)
    {
        lock (_jobs)
        {
            _jobs.Add((job, state));
            return (_jobs.Count).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public bool ChangeState(string jobId, IState state, string expectedState) => true;

    public void Clear()
    {
        lock (_jobs)
        {
            _jobs.Clear();
        }
    }

    /// <summary>Removes and returns everything queued so far.</summary>
    public IReadOnlyList<(Job Job, IState State)> Drain()
    {
        lock (_jobs)
        {
            var all = _jobs.ToList();
            _jobs.Clear();
            return all;
        }
    }
}

public sealed class NoQueueStats : IQueueStats
{
    public (long Pending, long Running)? Sizes() => null;
}

/// <summary>For CLI/test mode where no recurring schedule is registered.</summary>
public sealed class NullRecurringJobManager : IRecurringJobManager
{
    public void AddOrUpdate(string recurringJobId, Job job, string cronExpression, RecurringJobOptions options)
    {
    }

    public void Trigger(string recurringJobId)
    {
    }

    public void RemoveIfExists(string recurringJobId)
    {
    }
}
