using Hangfire;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;
using MimeKit;
using Shipyard.Api.Infrastructure.Storage;

namespace Shipyard.Api.Infrastructure.Mail;

public sealed class MailOptions
{
    public const string Section = "Mail";

    public string FromAddress { get; set; } = "hello@shipyard.test";

    public string FromName { get; set; } = "Shipyard";

    /// <summary>SMTP endpoint, e.g. "smtp://localhost:1025". Aspire supplies Mailpit's via ConnectionStrings:mailpit.</summary>
    public string? Smtp { get; set; }
}

/// <summary>Sends or queues mailables (Laravel: the Mail facade).</summary>
public interface IMailer
{
    /// <summary>Render and send right now (use inside jobs).</summary>
    Task SendAsync(Mailable mail, CancellationToken cancellationToken = default);

    /// <summary>Render now, deliver from a background job (Laravel: Mail::queue).</summary>
    Task QueueAsync(Mailable mail, CancellationToken cancellationToken = default);
}

/// <summary>Renders a Razor component to an HTML string with the built-in <see cref="HtmlRenderer"/> (Blade → Razor).</summary>
public sealed class MailRenderer(IServiceProvider services, ILoggerFactory loggerFactory)
{
    public async Task<string> RenderAsync(Mailable mail)
    {
        await using var renderer = new HtmlRenderer(services, loggerFactory);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Mail"] = mail });
            var output = await renderer.RenderComponentAsync(mail.Template, parameters);
            return output.ToHtmlString();
        });
    }
}

/// <summary>A rendered message, small enough to serialize into a Hangfire job argument.</summary>
public sealed record MailEnvelope(string ToEmail, string ToName, string Subject, string Html, IReadOnlyList<MailAttachment> Attachments);

public sealed class SmtpMailer(
    MailRenderer renderer,
    IBackgroundJobClient jobs,
    MailTransport transport) : IMailer
{
    public async Task SendAsync(Mailable mail, CancellationToken cancellationToken = default) =>
        await transport.DeliverAsync(await EnvelopeAsync(mail), cancellationToken);

    public async Task QueueAsync(Mailable mail, CancellationToken cancellationToken = default)
    {
        var envelope = await EnvelopeAsync(mail);
        jobs.Enqueue<MailTransport>("mail", t => t.DeliverAsync(envelope, CancellationToken.None));
    }

    private async Task<MailEnvelope> EnvelopeAsync(Mailable mail) =>
        new(mail.To.Email, mail.To.Name, mail.Subject, await renderer.RenderAsync(mail), mail.Attachments);
}

/// <summary>The SMTP side, also the Hangfire job target for queued mail.</summary>
public sealed class MailTransport(IOptions<MailOptions> options, IFileStorage storage, ILogger<MailTransport> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public async Task DeliverAsync(MailEnvelope envelope, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(new MailboxAddress(envelope.ToName, envelope.ToEmail));
        message.Subject = envelope.Subject;

        var body = new BodyBuilder { HtmlBody = envelope.Html };
        foreach (var attachment in envelope.Attachments)
        {
            var bytes = await storage.GetAsync(StorageDisk.Private, attachment.StoragePath, cancellationToken);
            body.Attachments.Add(attachment.FileName, bytes, ContentType.Parse(attachment.ContentType));
        }

        message.Body = body.ToMessageBody();

        var endpoint = new Uri(settings.Smtp ?? "smtp://localhost:1025");
        using var client = new SmtpClient();
        await client.ConnectAsync(endpoint.Host, endpoint.Port, SecureSocketOptions.None, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        logger.LogInformation("Sent mail \"{Subject}\" to {To}", envelope.Subject, envelope.ToEmail);
    }
}
