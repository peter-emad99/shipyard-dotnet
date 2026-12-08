using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shipyard.Api.Infrastructure;
using Shipyard.Api.Infrastructure.Auth;
using Shipyard.Api.Infrastructure.Persistence;

namespace Shipyard.Api.Cli;

public sealed class UserCommands(AppDbContext db, IOptions<AppOptions> app)
{
    public async Task<int> PromoteAsync(string? email, CancellationToken ct)
    {
        var interactive = string.IsNullOrWhiteSpace(email);
        if (interactive)
        {
            var candidates = await db.Users.Where(u => !u.IsAdmin).OrderBy(u => u.Email).Select(u => u.Email!).Take(10).ToListAsync(ct);
            if (candidates.Count > 0)
            {
                Console.WriteLine("Non-admin users: " + string.Join(", ", candidates));
            }

            Console.Write("Which user should become an admin? ");
            email = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(email))
            {
                throw new CommandException("An email address is required.");
            }
        }

        var normalized = email!.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct)
            ?? throw new CommandException($"User \"{email.Trim()}\" not found.");

        if (user.IsAdmin)
        {
            Output.Info($"{user.Name} ({user.Email}) is already an admin.");
            return 0;
        }

        if (interactive)
        {
            Console.Write($"Promote {user.Name} ({user.Email}) to administrator? (yes/no) [no] ");
            if (Console.ReadLine()?.Trim().ToLowerInvariant() is not ("y" or "yes"))
            {
                return 0;
            }
        }

        user.IsAdmin = true;
        await db.SaveChangesAsync(ct);
        Output.Success($"Promoted {user.Name} ({user.Email}) to admin.");
        return 0;
    }

    public async Task<int> IssueTokenAsync(string email, CancellationToken ct)
    {
        var normalized = email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct)
            ?? throw new CommandException($"User \"{email.Trim()}\" not found.");

        var plain = ApiTokens.IssueFor(user);
        await db.SaveChangesAsync(ct);

        Output.Success($"Issued API token for {user.Name} ({user.Email})");
        Console.WriteLine();
        Console.WriteLine("  Personal API Token");
        Console.WriteLine($"  {plain}");
        Console.WriteLine();
        Console.WriteLine($"  curl -H \"Authorization: Bearer {plain}\" {app.Value.ApiUrl.TrimEnd('/')}/api/me");
        return 0;
    }
}
