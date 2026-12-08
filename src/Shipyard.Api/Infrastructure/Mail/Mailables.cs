using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Mail.Templates;

namespace Shipyard.Api.Infrastructure.Mail;

public sealed record MailRecipient(string Email, string Name)
{
    public static MailRecipient Of(User user) => new(user.Email ?? "", user.Name);
}

/// <summary>A file stored on the private disk that should be attached when the mail is sent.</summary>
public sealed record MailAttachment(string StoragePath, string FileName, string ContentType);

/// <summary>
/// Base class for every email (Laravel: a Mailable). <see cref="Template"/> is the Razor component that renders the body;
/// it receives the mailable itself as its <c>Mail</c> parameter.
/// </summary>
public abstract record Mailable
{
    public required MailRecipient To { get; init; }

    public abstract string Subject { get; }

    public abstract Type Template { get; }

    public virtual IReadOnlyList<MailAttachment> Attachments => [];
}

public sealed record WelcomeMail(string UserName, string DashboardUrl) : Mailable
{
    public override string Subject => "Welcome to Shipyard";

    public override Type Template => typeof(WelcomeTemplate);
}

public sealed record GettingStartedTipsMail(string UserName, string ProjectsUrl) : Mailable
{
    public override string Subject => "Quick tips to get started in Shipyard";

    public override Type Template => typeof(GettingStartedTipsTemplate);
}

public sealed record TaskAssignedMail(string TaskTitle, string ProjectName, string AssignedBy, string TaskUrl) : Mailable
{
    public override string Subject => $"Assigned to you: {TaskTitle}";

    public override Type Template => typeof(TaskAssignedTemplate);
}

public sealed record DueSoonTask(string Title, TaskPriority Priority);

public sealed record DueSoonMail(string UserName, IReadOnlyList<DueSoonTask> Tasks, string TasksUrl) : Mailable
{
    public override string Subject => $"You have {Tasks.Count} task(s) due tomorrow";

    public override Type Template => typeof(DueSoonTemplate);
}

public sealed record ReviewRequestedMail(string TaskTitle, string ProjectName, string TaskUrl, string ApproveUrl) : Mailable
{
    public override string Subject => $"Review requested: {TaskTitle}";

    public override Type Template => typeof(ReviewRequestedTemplate);
}

public sealed record ExportReadyMail(string ProjectName, string ProjectSlug, int RowCount, string FilePath) : Mailable
{
    public override string Subject => $"Export ready: {ProjectName}";

    public override Type Template => typeof(ExportReadyTemplate);

    public override IReadOnlyList<MailAttachment> Attachments => [new(FilePath, $"{ProjectSlug}-tasks.csv", "text/csv")];
}

public sealed record VerifyEmailMail(string UserName, string VerifyUrl) : Mailable
{
    public override string Subject => "Verify Email Address";

    public override Type Template => typeof(VerifyEmailTemplate);
}

public sealed record ResetPasswordMail(string UserName, string ResetUrl) : Mailable
{
    public override string Subject => "Reset Password Notification";

    public override Type Template => typeof(ResetPasswordTemplate);
}
