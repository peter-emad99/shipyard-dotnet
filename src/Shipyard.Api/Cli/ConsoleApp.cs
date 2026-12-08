using System.CommandLine;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Infrastructure;
using Shipyard.Api.Infrastructure.Persistence;
using Shipyard.Api.Infrastructure.Persistence.Seeding;

namespace Shipyard.Api.Cli;

/// <summary>
/// Console commands (Laravel: `php artisan …`). We use a CLI mode of the API project rather than a separate console
/// project: `dotnet run --project src/Shipyard.Api -- users:promote a@b.c`. That way commands share every service
/// registration, configuration source and user-secret of the API, exactly like artisan shares your app container.
/// System.CommandLine does the argument parsing, help text and exit codes.
/// </summary>
public static class ConsoleApp
{
    private static readonly string[] Names = ["users:promote", "api-tokens:issue", "tasks:overdue", "inspire", "migrate", "db:seed"];

    public static bool IsCommand(string[] args) =>
        args.Length > 0 && (Names.Contains(args[0]) || args[0] == "list");

    public static async Task<int> RunAsync(string[] args)
    {
        var root = new RootCommand("Shipyard console commands");

        var promoteEmail = new Argument<string?>("email") { Description = "Email address of the user to promote", Arity = ArgumentArity.ZeroOrOne };
        var promote = new Command("users:promote", "Grant administrator access to a user") { promoteEmail };
        promote.SetAction((p, ct) => WithServicesAsync((sp, c) => sp.GetRequiredService<UserCommands>().PromoteAsync(p.GetValue(promoteEmail), c), ct));

        var tokenEmail = new Argument<string>("email") { Description = "Email address of the user" };
        var issue = new Command("api-tokens:issue", "Generate a personal bearer API token for a user") { tokenEmail };
        issue.SetAction((p, ct) => WithServicesAsync((sp, c) => sp.GetRequiredService<UserCommands>().IssueTokenAsync(p.GetValue(tokenEmail)!, c), ct));

        var days = new Option<int>("--days") { Description = "Only include tasks overdue by at least this many days", DefaultValueFactory = _ => 0 };
        var quiet = new Option<bool>("--quiet", "-q") { Description = "Do not print the table" };
        var overdue = new Command("tasks:overdue", "List open tasks past their due date") { days, quiet };
        overdue.SetAction((p, ct) => WithServicesAsync(
            (sp, c) => sp.GetRequiredService<OverdueTasksCommand>().RunAsync(p.GetValue(days), p.GetValue(quiet) ? TextWriter.Null : Console.Out, c), ct));

        var inspire = new Command("inspire", "Display an inspiring quote");
        inspire.SetAction(_ =>
        {
            Console.WriteLine(Inspiring.Quote());
            return 0;
        });

        var migrate = new Command("migrate", "Apply pending EF Core migrations");
        migrate.SetAction((_, ct) => WithServicesAsync(async (sp, c) =>
        {
            await sp.GetRequiredService<AppDbContext>().Database.MigrateAsync(c);
            Output.Success("Database migrated.");
            return 0;
        }, ct));

        var seed = new Command("db:seed", "Seed the demo data (only when the users table is empty)");
        seed.SetAction((_, ct) => WithServicesAsync(async (sp, c) =>
        {
            await DatabaseSeeder.SeedAsync(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<TimeProvider>(), c);
            Output.Success("Database seeded.");
            return 0;
        }, ct));

        root.Subcommands.Add(promote);
        root.Subcommands.Add(issue);
        root.Subcommands.Add(overdue);
        root.Subcommands.Add(inspire);
        root.Subcommands.Add(migrate);
        root.Subcommands.Add(seed);

        // `list` mirrors `php artisan list`.
        return await root.Parse(args is ["list"] ? ["--help"] : args).InvokeAsync();
    }

    /// <summary>Boots the same container as the web app (without starting Kestrel or the Hangfire server) and runs a command in a scope.</summary>
    private static async Task<int> WithServicesAsync(Func<IServiceProvider, CancellationToken, Task<int>> run, CancellationToken ct)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jobs:RunServer"] = "false",
            ["Database:SeedDemoData"] = "false",
            ["Serilog:MinimumLevel:Default"] = "Warning",
        });
        builder.AddShipyardApi();
        await using var app = builder.Build();
        await using var scope = app.Services.CreateAsyncScope();
        try
        {
            return await run(scope.ServiceProvider, ct);
        }
        catch (CommandException ex)
        {
            Output.Error(ex.Message);
            return 1;
        }
    }
}

public sealed class CommandException(string message) : Exception(message);

/// <summary>Tiny colored output helpers (Laravel: $this->info / warn / error / table).</summary>
public static class Output
{
    public static void Success(string message) => Write(ConsoleColor.Green, "SUCCESS", message);

    public static void Info(string message) => Write(ConsoleColor.Cyan, "INFO", message);

    public static void Warn(string message) => Write(ConsoleColor.Yellow, "WARN", message);

    public static void Error(string message) => Write(ConsoleColor.Red, "ERROR", message, Console.Error);

    public static void Table(TextWriter writer, string[] headers, IReadOnlyList<string[]> rows)
    {
        var widths = headers.Select((h, i) => Math.Max(h.Length, rows.Count == 0 ? 0 : rows.Max(r => r[i].Length))).ToArray();
        var line = "+" + string.Join("+", widths.Select(w => new string('-', w + 2))) + "+";
        writer.WriteLine(line);
        writer.WriteLine("| " + string.Join(" | ", headers.Select((h, i) => h.PadRight(widths[i]))) + " |");
        writer.WriteLine(line);
        foreach (var row in rows)
        {
            writer.WriteLine("| " + string.Join(" | ", row.Select((c, i) => c.PadRight(widths[i]))) + " |");
        }

        writer.WriteLine(line);
    }

    private static void Write(ConsoleColor color, string label, string message, TextWriter? writer = null)
    {
        writer ??= Console.Out;
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = color;
        writer.Write($"  {label} ");
        Console.ForegroundColor = previous;
        writer.WriteLine(message);
    }
}

public static class Inspiring
{
    private static readonly string[] Quotes =
    [
        "Simplicity is the ultimate sophistication. - Leonardo da Vinci",
        "Make it work, make it right, make it fast. - Kent Beck",
        "The best way to predict the future is to invent it. - Alan Kay",
        "Well begun is half done. - Aristotle",
        "It always seems impossible until it's done. - Nelson Mandela",
        "Act only according to that maxim whereby you can, at the same time, will that it should become a universal law. - Immanuel Kant",
        "Very little is needed to make a happy life. - Marcus Aurelius",
        "Smile, breathe, and go slowly. - Thich Nhat Hanh",
    ];

    public static string Quote() => Quotes[Random.Shared.Next(Quotes.Length)];
}
