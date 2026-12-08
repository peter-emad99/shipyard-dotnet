namespace Shipyard.Api.Domain;

// Enums are stored and serialized in snake_case ("in_progress") to match the reference API.

public enum ProjectRole
{
    Owner,
    Editor,
    Viewer,
}

public enum TaskItemStatus
{
    Todo,
    InProgress,
    Review,
    Done,
}

public enum TaskPriority
{
    Low,
    Medium,
    High,
    Urgent,
}

public static class ProjectRoleExtensions
{
    public static string Label(this ProjectRole role) => role switch
    {
        ProjectRole.Owner => "an owner",
        ProjectRole.Editor => "an editor",
        ProjectRole.Viewer => "a viewer",
        _ => role.ToString().ToLowerInvariant(),
    };
}

public static class ProjectColors
{
    public const string Default = "indigo";

    public static readonly IReadOnlyList<string> All = ["indigo", "emerald", "amber", "rose", "sky", "violet"];
}
