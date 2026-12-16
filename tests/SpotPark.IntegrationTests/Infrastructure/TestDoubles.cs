using System.Collections.Concurrent;
using SpotPark.Application.Interfaces;

namespace SpotPark.IntegrationTests.Infrastructure;

/// <summary>Collects e-mails instead of sending them, so tests can follow the confirmation link.</summary>
public class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<(string To, string Subject, string Body)> _sent = new();

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        _sent.Enqueue((to, subject, htmlBody));
        return Task.CompletedTask;
    }

    public string LastBodyFor(string to) =>
        _sent.Where(m => m.To.Equals(to, StringComparison.OrdinalIgnoreCase)).Select(m => m.Body).LastOrDefault()
        ?? throw new InvalidOperationException($"No e-mail sent to {to}");
}

/// <summary>Real time by default; a test can shift it forward (e.g. past a payment deadline).</summary>
public class TestClock : TimeProvider
{
    private long _offsetTicks;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow.AddTicks(Interlocked.Read(ref _offsetTicks));
    public void Advance(TimeSpan by) => Interlocked.Add(ref _offsetTicks, by.Ticks);
    public void Reset() => Interlocked.Exchange(ref _offsetTicks, 0);
}
