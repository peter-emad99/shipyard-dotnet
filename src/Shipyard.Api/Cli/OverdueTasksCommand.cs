using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Cli;

/// <summary>
/// `tasks:overdue [--days N] [--quiet]`. Exits 1 when anything is overdue, so it doubles as a monitoring check.
/// The hourly schedule calls <see cref="RunAsync"/> directly from a Hangfire recurring job.
/// </summary>
public sealed class OverdueTasksCommand(AppDbContext db, TimeProvider clock)
{
    public async Task<int> RunAsync(int days, TextWriter output, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-days);
        var tasks = await db.Tasks
            .AsNoTracking()
            .Where(t => t.CompletedAt == null && t.DueOn != null && t.DueOn < cutoff)
            .OrderBy(t => t.DueOn).ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Id,
                Project = t.Project!.Name,
                t.Title,
                t.Priority,
                Assignee = t.Assignee != null ? t.Assignee.Name : "Unassigned",
                t.DueOn,
            })
            .ToListAsync(ct);

        if (tasks.Count == 0)
        {
            if (output != TextWriter.Null)
            {
                Output.Info("No overdue tasks.");
            }

            return 0;
        }

        Output.Table(output, ["ID", "Project", "Task", "Priority", "Assignee", "Due"], [.. tasks.Select(t => new[]
        {
            t.Id.ToString(CultureInfo.InvariantCulture),
            t.Project,
            t.Title,
            t.Priority.ToString().ToLowerInvariant(),
            t.Assignee,
            t.DueOn!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        })]);

        if (output != TextWriter.Null)
        {
            Output.Warn($"{tasks.Count} overdue task(s).");
        }

        return 1;
    }
}
