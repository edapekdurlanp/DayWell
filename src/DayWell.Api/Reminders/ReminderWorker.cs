namespace DayWell.Api.Reminders;

/// <summary>
/// Sleeps until the next reminder is due and wakes up early when a calendar changes.
/// It does not poll, so a database that suspends when idle is left alone.
/// </summary>
internal sealed class ReminderWorker(IServiceScopeFactory scopes, ReminderSignal signal, TimeProvider clock, ILogger<ReminderWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan LongestSleep = TimeSpan.FromHours(1);
    private static readonly TimeSpan AfterError = TimeSpan.FromMinutes(1);

    /// <summary>
    /// A free server needs up to a minute to wake up and then stays awake for 15. In the middle there is room
    /// for a call that comes early or late.
    /// </summary>
    private static readonly TimeSpan WakeUpBefore = TimeSpan.FromMinutes(8);

    private DateTimeOffset? _wakesUpFor;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var sleep = AfterError;

            try
            {
                while (await RunAsync(sender => sender.SendOneAsync(stoppingToken)))
                {
                }

                await SetWakeUpCallAsync(stoppingToken);

                var next = await RunAsync(sender => sender.NextDueAsync(stoppingToken));
                sleep = next - clock.GetUtcNow() is { } wait && wait < LongestSleep ? wait : LongestSleep;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Reminders could not be processed");
            }

            await signal.WaitAsync(sleep > TimeSpan.Zero ? sleep : TimeSpan.Zero, stoppingToken);
        }
    }

    /// <summary>Nobody knows when the server will fall asleep, so the call is arranged right after every change.</summary>
    private async Task SetWakeUpCallAsync(CancellationToken cancellation)
    {
        await using var scope = scopes.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<IWakeUpCall>() is not { } call)
        {
            return;
        }

        var next = await scope.ServiceProvider.GetRequiredService<ReminderSender>().NextMailAsync(cancellation);

        if (next is not null && next != _wakesUpFor)
        {
            await call.SetAsync(next.Value - WakeUpBefore, cancellation);
            _wakesUpFor = next;
        }
    }

    private async Task<T> RunAsync<T>(Func<ReminderSender, Task<T>> action)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ReminderSender>());
    }
}
