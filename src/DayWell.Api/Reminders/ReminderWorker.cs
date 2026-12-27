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

                var next = await RunAsync(sender => sender.NextDueAsync(stoppingToken));
                sleep = next - clock.GetUtcNow() is { } wait && wait < LongestSleep ? wait : LongestSleep;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Reminders could not be processed");
            }

            await signal.WaitAsync(sleep > TimeSpan.Zero ? sleep : TimeSpan.Zero, stoppingToken);
        }
    }

    private async Task<T> RunAsync<T>(Func<ReminderSender, Task<T>> action)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ReminderSender>());
    }
}
