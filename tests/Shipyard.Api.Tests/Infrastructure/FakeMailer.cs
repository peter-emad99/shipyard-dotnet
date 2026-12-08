using Shipyard.Api.Infrastructure.Mail;

namespace Shipyard.Api.Tests.Infrastructure;

/// <summary>Records mailables instead of sending them (Laravel: Mail::fake()).</summary>
public sealed class FakeMailer : IMailer
{
    private readonly List<Mailable> _sent = [];
    private readonly List<Mailable> _queued = [];

    public IReadOnlyList<Mailable> Sent
    {
        get
        {
            lock (_sent)
            {
                return [.. _sent];
            }
        }
    }

    public IReadOnlyList<Mailable> Queued
    {
        get
        {
            lock (_queued)
            {
                return [.. _queued];
            }
        }
    }

    public Task SendAsync(Mailable mail, CancellationToken cancellationToken = default)
    {
        lock (_sent)
        {
            _sent.Add(mail);
        }

        return Task.CompletedTask;
    }

    public Task QueueAsync(Mailable mail, CancellationToken cancellationToken = default)
    {
        lock (_queued)
        {
            _queued.Add(mail);
        }

        return Task.CompletedTask;
    }

    public T AssertQueued<T>(Func<T, bool>? predicate = null) where T : Mailable
    {
        var match = Queued.OfType<T>().FirstOrDefault(m => predicate?.Invoke(m) ?? true);
        match.ShouldNotBeNull($"Expected a queued {typeof(T).Name}.");
        return match;
    }

    public T AssertSent<T>(Func<T, bool>? predicate = null) where T : Mailable
    {
        var match = Sent.OfType<T>().FirstOrDefault(m => predicate?.Invoke(m) ?? true);
        match.ShouldNotBeNull($"Expected a sent {typeof(T).Name}.");
        return match;
    }

    public void Clear()
    {
        lock (_sent)
        {
            _sent.Clear();
        }

        lock (_queued)
        {
            _queued.Clear();
        }
    }
}
