using Bogus;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Domain;

namespace Shipyard.Api.Infrastructure.Persistence.Seeding;

/// <summary>
/// Demo data matching the reference seeders (Laravel: DatabaseSeeder). Runs from EF Core's UseSeeding hook after
/// migrations, only when the database has no users yet, and with model events switched off.
/// Every demo account's password is "password".
/// </summary>
public static class DatabaseSeeder
{
    public const string DemoPassword = "password";

    public static async Task SeedAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        using var _ = db.SuppressEvents();
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var hasher = new PasswordHasher<User>();

        User MakeUser(string name, string email, bool admin = false)
        {
            var user = new User
            {
                Name = name,
                Email = email,
                UserName = email,
                NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(),
                SecurityStamp = Guid.NewGuid().ToString("N"),
                IsAdmin = admin,
            };
            user.MarkEmailVerified(now);
            user.PasswordHash = hasher.HashPassword(user, DemoPassword);
            return user;
        }

        var testUser = MakeUser("Test User", "test@example.com", admin: true);
        var abigail = MakeUser("Abigail Otwell", "abigail@example.com");
        var james = MakeUser("James Brooks", "james@example.com");
        var faker = new Faker { Random = new Randomizer(42) };
        var teammates = Enumerable.Range(0, 5)
            .Select(i => MakeUser(faker.Name.FullName(), $"teammate{i + 1}@example.com"))
            .ToList();

        db.Users.AddRange([testUser, abigail, james, .. teammates]);
        await db.SaveChangesAsync(ct);

        // Project 1: Website relaunch
        var website = await CreateProjectAsync(db, testUser, "Website relaunch", "website-relaunch", "rose",
            "Redesigning the marketing site, docs hub, and interactive onboarding flow for v2.",
            new() { [testUser.Id] = ProjectRole.Owner, [abigail.Id] = ProjectRole.Editor, [james.Id] = ProjectRole.Viewer },
            teammates, ct);

        await SeedNamedTasksAsync(db, website, testUser, today, now,
        [
            new("Finalize hero typography and color palette",
                "Lock down the serif display pairing and confirm WCAG AA contrast across light and dark modes.",
                TaskItemStatus.Done, TaskPriority.High, abigail, -3, Completed: true,
                Comment: "Contrast ratios passed AA across both themes.",
                Checklist: [("Audit heading contrast in dark mode", true), ("Publish CSS custom properties", true)]),
            new("Ship real-time project activity stream",
                "Wire SignalR groups and live queries so task changes show up across open tabs.",
                TaskItemStatus.InProgress, TaskPriority.Urgent, testUser, 1,
                Comment: "Hub groups and channel authorization are wired; polishing presence badges next.",
                Checklist: [("Authorize project channel", true), ("Push ProjectStatsRefreshed to the project group", true), ("Verify presence viewer avatars in two browsers", false)]),
            new("Review API rate limit documentation",
                "Confirm bearer token examples, curl snippets, and 429 Retry-After headers match the API.",
                TaskItemStatus.Review, TaskPriority.Medium, abigail, 2,
                Comment: "Ready for review — updated the curl examples with shp_ token format.",
                Checklist: [("Test /api/me with personal token", true), ("Verify 429 response body", false)]),
            new("Build CSV and streamed JSON project exports",
                "Run CSV generation as chained Hangfire jobs with SSE progress updates and stream JSON straight from the database.",
                TaskItemStatus.Todo, TaskPriority.High, testUser, 4,
                Comment: "Will use TypedResults.ServerSentEvents for progress and IAsyncEnumerable for the JSON download."),
            new("Audit stale database indexes before launch",
                "Inspect query plans on tasks(project_id, status) and tasks(assignee_id, due_on) with EXPLAIN ANALYZE.",
                TaskItemStatus.InProgress, TaskPriority.Medium, james, -2,
                Comment: "Overdue check: composite indexes are covering the main list filters."),
            new("Write the Laravel to .NET concept map",
                "Highlight idiomatic ASP.NET Core patterns: Minimal APIs, EF Core, Identity, Hangfire, and SignalR.",
                TaskItemStatus.Todo, TaskPriority.Low, abigail, 7,
                Comment: "Outlined side-by-side snippets for routing, models, queues, and policies."),
        ], ct);

        List<User> everyone = [testUser, abigail, james, .. teammates];
        TaskItemStatus[] openStatuses = [TaskItemStatus.Todo, TaskItemStatus.InProgress, TaskItemStatus.Review];
        TaskPriority[] priorities = [TaskPriority.Low, TaskPriority.Medium, TaskPriority.High, TaskPriority.Urgent];

        for (var i = 0; i < 18; i++)
        {
            db.Tasks.Add(new TaskItem
            {
                ProjectId = website.Id,
                CreatorId = testUser.Id,
                AssigneeId = everyone[i % everyone.Count].Id,
                Title = $"Launch checklist item #{i + 1}",
                Body = "Generated demo task for testing filters, pagination, reports, and Kanban columns.",
                Status = openStatuses[i % openStatuses.Length],
                Priority = priorities[i % priorities.Length],
                DueOn = today.AddDays((i % 15) - 3),
            });
        }

        for (var i = 0; i < 20; i++)
        {
            var daysAgo = i % 14;
            db.Tasks.Add(new TaskItem
            {
                ProjectId = website.Id,
                CreatorId = testUser.Id,
                AssigneeId = everyone[i % everyone.Count].Id,
                Title = $"Completed milestone #{i + 1}",
                Body = "Shipped work contributing to 14-day throughput and leaderboard metrics.",
                Status = TaskItemStatus.Done,
                Priority = priorities[i % priorities.Length],
                DueOn = today.AddDays(-daysAgo),
                CompletedAt = now.AddHours(-((daysAgo * 24) + 2)),
            });
        }

        for (var offset = 13; offset >= 0; offset--)
        {
            db.ProjectSnapshots.Add(new ProjectSnapshot
            {
                ProjectId = website.Id,
                Day = today.AddDays(-offset),
                OpenTasks = 28 - ((13 - offset) / 2),
                DoneTasks = 8 + (13 - offset),
            });
        }

        await db.SaveChangesAsync(ct);

        // Project 2: Mobile app
        var mobile = await CreateProjectAsync(db, abigail, "Mobile app", "mobile-app", "emerald",
            "iOS and Android companion client sharing the bearer-token Shipyard API.",
            new() { [abigail.Id] = ProjectRole.Owner, [testUser.Id] = ProjectRole.Editor }, [], ct);

        await SeedNamedTasksAsync(db, mobile, abigail, today, now,
        [
            new("Implement offline task queue sync",
                "Persist pending completion toggles locally and replay them against POST /api/tasks/{task}/completion.",
                TaskItemStatus.InProgress, TaskPriority.High, testUser, 2,
                Comment: "Idempotent completion endpoint makes retries straightforward."),
            new("Add push notification deep links", "Route incoming inbox notifications straight to the task screen.",
                TaskItemStatus.Todo, TaskPriority.Medium, abigail, 5, Comment: "Mapping /tasks/{id} URLs into native routes."),
            new("Design compact dark-mode task cards", "Ensure priority pills and due dates remain readable on 375px viewports.",
                TaskItemStatus.Review, TaskPriority.Medium, testUser, 1, Comment: "Ready for Abigail's review."),
            new("Verify TestFlight signing certificates", "Rotate expiring distribution profiles before beta cut.",
                TaskItemStatus.Done, TaskPriority.Low, abigail, -1, Completed: true, Comment: "Certificates renewed and verified in CI."),
        ], ct);

        // Project 3: Infrastructure
        var infra = await CreateProjectAsync(db, testUser, "Infrastructure", "infrastructure", "sky",
            "Container builds, Postgres backups, SignalR scaling, and observability.",
            new() { [testUser.Id] = ProjectRole.Owner, [james.Id] = ProjectRole.Editor }, [], ct);

        await SeedNamedTasksAsync(db, infra, testUser, today, now,
        [
            new("Configure the Aspire AppHost for local development",
                "Run the API, Angular, Postgres, Redis, Mailpit and MinIO with one `aspire run`.",
                TaskItemStatus.InProgress, TaskPriority.High, james, 3, Comment: "The dashboard shows logs, traces and metrics for every resource."),
            new("Verify nightly project snapshot schedule", "Confirm SnapshotProjects runs at 23:55 as a Hangfire recurring job.",
                TaskItemStatus.Todo, TaskPriority.Medium, testUser, 6, Comment: "Check RecurringSchedule.cs and run the tasks:overdue smoke test."),
            new("Set up webhook HMAC signature verification",
                "Sign outbound task.completed payloads with SHA-256 and encrypted per-project secrets.",
                TaskItemStatus.Done, TaskPriority.Urgent, james, -2, Completed: true,
                Comment: "Verified signature header format X-Shipyard-Signature: sha256=..."),
        ], ct);

        db.InboxItems.Add(new InboxItem
        {
            UserId = testUser.Id,
            Title = "Welcome to Shipyard for .NET",
            Body = "Explore Website relaunch, open two browsers to see live updates, or move a task to review to start the approval flow.",
            Url = "/projects/website-relaunch",
        });
        await db.SaveChangesAsync(ct);
    }

    private sealed record NamedTask(
        string Title,
        string Body,
        TaskItemStatus Status,
        TaskPriority Priority,
        User? Assignee,
        int DueOffset,
        bool Completed = false,
        string? Comment = null,
        (string Title, bool Done)[]? Checklist = null);

    private static async Task<Project> CreateProjectAsync(
        AppDbContext db, User owner, string name, string slug, string color, string description,
        Dictionary<long, ProjectRole> roles, IEnumerable<User> extraEditors, CancellationToken ct)
    {
        var project = new Project { OwnerId = owner.Id, Name = name, Slug = slug, Color = color, Description = description };
        foreach (var (userId, role) in roles)
        {
            project.Members.Add(new ProjectMember { UserId = userId, Role = role });
        }

        foreach (var editor in extraEditors.Where(u => !roles.ContainsKey(u.Id)))
        {
            project.Members.Add(new ProjectMember { UserId = editor.Id, Role = ProjectRole.Editor });
        }

        db.Projects.Add(project);
        await db.SaveChangesAsync(ct);
        db.Activities.Add(Activity.ForProject(project.Id, owner.Id, $"created project {project.Name}"));
        await db.SaveChangesAsync(ct);
        return project;
    }

    private static async Task SeedNamedTasksAsync(
        AppDbContext db, Project project, User creator, DateOnly today, DateTimeOffset now, NamedTask[] items, CancellationToken ct)
    {
        foreach (var item in items)
        {
            var task = new TaskItem
            {
                ProjectId = project.Id,
                CreatorId = creator.Id,
                AssigneeId = item.Assignee?.Id,
                Title = item.Title,
                Body = item.Body,
                Status = item.Status,
                Priority = item.Priority,
                DueOn = today.AddDays(item.DueOffset),
                CompletedAt = item.Completed ? now.AddHours(-24) : null,
            };
            foreach (var (title, done) in item.Checklist ?? [])
            {
                task.Checklist.Add(new ChecklistItem { Title = title, Done = done });
            }

            if (item.Comment is not null && item.Assignee is not null)
            {
                task.Comments.Add(new Comment { UserId = item.Assignee.Id, Body = item.Comment });
            }

            db.Tasks.Add(task);
            await db.SaveChangesAsync(ct);
            db.Activities.Add(Activity.ForTask(task.Id, creator.Id, $"created task \"{task.Title}\""));
        }

        await db.SaveChangesAsync(ct);
    }
}
