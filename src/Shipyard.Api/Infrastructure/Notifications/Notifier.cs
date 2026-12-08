using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Mail;
using Shipyard.Api.Infrastructure.Persistence;
using Shipyard.Api.Infrastructure.Realtime;

namespace Shipyard.Api.Infrastructure.Notifications;

/// <summary>What lands in the database inbox (reference: notifications.InboxMessage).</summary>
public sealed record InboxMessage(string Title, string Body, string? Url = null);

/// <summary>
/// A notification decides per recipient which channels it uses (Laravel: Notification::via + toMail + toDatabase).
/// </summary>
public abstract record Notification
{
    public virtual Mailable? ToMail(User notifiable) => null;

    public virtual InboxMessage? ToInbox(User notifiable) => null;
}

public interface INotifier
{
    Task SendAsync(User notifiable, Notification notification, CancellationToken cancellationToken = default);
}

/// <summary>
/// Delivers notifications: the inbox row is written and pushed over SignalR right away; the email is queued.
/// </summary>
public sealed class Notifier(AppDbContext db, IMailer mailer, IBroadcaster broadcaster) : INotifier
{
    public async Task SendAsync(User notifiable, Notification notification, CancellationToken cancellationToken = default)
    {
        if (notification.ToInbox(notifiable) is { } inbox)
        {
            db.InboxItems.Add(new InboxItem { UserId = notifiable.Id, Title = inbox.Title, Body = inbox.Body, Url = inbox.Url });
            await db.SaveChangesAsync(cancellationToken);
            await PushUnreadAsync(notifiable.Id, cancellationToken);
        }

        if (notification.ToMail(notifiable) is { } mail)
        {
            await mailer.QueueAsync(mail, cancellationToken);
        }
    }

    public async Task PushUnreadAsync(long userId, CancellationToken cancellationToken)
    {
        var unread = await db.InboxItems.CountAsync(i => i.UserId == userId && i.ReadAt == null, cancellationToken);
        await broadcaster.BroadcastAsync(new InboxUpdated(userId, unread), cancellationToken: cancellationToken);
    }
}

// The app's notifications (reference: notifications/notifications.go).

public sealed record TaskAssignedNotice(string TaskTitle, string ProjectName, string AssignedBy, string TaskUrl, string TaskPath) : Notification
{
    public override Mailable ToMail(User notifiable) =>
        new TaskAssignedMail(TaskTitle, ProjectName, AssignedBy, TaskUrl) { To = MailRecipient.Of(notifiable) };

    public override InboxMessage ToInbox(User notifiable) =>
        new($"Assigned: {TaskTitle}", $"{AssignedBy} assigned you this task in {ProjectName}.", TaskPath);
}

public sealed record DueSoonNotice(IReadOnlyList<DueSoonTask> Tasks, string TasksUrl) : Notification
{
    /// <summary>Mail only when the user keeps the daily digest on.</summary>
    public override Mailable? ToMail(User notifiable) => notifiable.Preferences.Digest
        ? new DueSoonMail(notifiable.Name, Tasks, TasksUrl) { To = MailRecipient.Of(notifiable) }
        : null;

    public override InboxMessage ToInbox(User notifiable) =>
        new($"{Tasks.Count} task(s) due tomorrow", "Check your upcoming tasks to stay ahead of tomorrow's deadlines.", "/tasks");
}

public sealed record ReviewRequestedNotice(string TaskTitle, string ProjectName, string TaskUrl, string TaskPath, string ApproveUrl) : Notification
{
    public override Mailable ToMail(User notifiable) =>
        new ReviewRequestedMail(TaskTitle, ProjectName, TaskUrl, ApproveUrl) { To = MailRecipient.Of(notifiable) };

    public override InboxMessage ToInbox(User notifiable) =>
        new($"Review requested: {TaskTitle}", $"Your review is needed on {TaskTitle} in {ProjectName}.", TaskPath);
}

/// <summary>Inbox-only notice (export ready/failed, joined a project, review timed out).</summary>
public sealed record InboxNotice(string Title, string Body, string? Url = null) : Notification
{
    public override InboxMessage ToInbox(User notifiable) => new(Title, Body, Url);
}
