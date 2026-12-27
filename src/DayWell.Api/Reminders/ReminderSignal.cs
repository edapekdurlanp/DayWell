using System.Threading.Channels;

namespace DayWell.Api.Reminders;

/// <summary>Wakes the reminder worker when a calendar changes, so it does not have to keep asking the database.</summary>
public sealed class ReminderSignal
{
    private readonly Channel<bool> _changes =
        Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void CalendarChanged() => _changes.Writer.TryWrite(true);

    /// <summary>Returns when a calendar changes or the time is up, whichever comes first.</summary>
    public async Task WaitAsync(TimeSpan atMost, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(atMost);

        try
        {
            await _changes.Reader.ReadAsync(limit.Token);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            // The time is up.
        }
    }
}
