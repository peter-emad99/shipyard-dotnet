namespace Shipyard.Api.Domain;

public sealed class Project : Entity, IHasTimestamps
{
    public long Id { get; set; }

    public long OwnerId { get; set; }

    public User? Owner { get; set; }

    public string Name { get; set; } = "";

    public string Slug { get; set; } = "";

    public string? Description { get; set; }

    public string Color { get; set; } = ProjectColors.Default;

    public string? WebhookUrl { get; set; }

    /// <summary>Ciphertext from <c>SecretProtector</c> (ASP.NET Core Data Protection), never the plain secret.</summary>
    public string? WebhookSecret { get; set; }

    public bool WaitForChecks { get; set; }

    public DateTimeOffset? ArchivedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProjectMember> Members { get; set; } = [];

    public List<TaskItem> Tasks { get; set; } = [];

    public bool IsArchived => ArchivedAt is not null;

    public bool HasWebhook => !string.IsNullOrWhiteSpace(WebhookUrl);

    /// <summary>Slug like "website-relaunch-x8k2pq" (Laravel: Str::slug + random suffix in a creating hook).</summary>
    public static string MakeSlug(string name)
    {
        var chars = name.Trim().ToLowerInvariant()
            .Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')
            .ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length == 0)
        {
            slug = "project";
        }

        const string alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";
        var suffix = string.Create(6, alphabet, static (span, a) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = a[System.Security.Cryptography.RandomNumberGenerator.GetInt32(a.Length)];
            }
        });

        return $"{slug}-{suffix}";
    }
}

/// <summary>The project_user pivot with a role (Laravel: belongsToMany ... withPivot('role')).</summary>
public sealed class ProjectMember : IHasTimestamps
{
    public long ProjectId { get; set; }

    public Project? Project { get; set; }

    public long UserId { get; set; }

    public User? User { get; set; }

    public ProjectRole Role { get; set; } = ProjectRole.Editor;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ProjectSnapshot
{
    public long ProjectId { get; set; }

    public DateOnly Day { get; set; }

    public long OpenTasks { get; set; }

    public long DoneTasks { get; set; }
}
