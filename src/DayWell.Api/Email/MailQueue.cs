using System.Threading.Channels;

namespace DayWell.Api.Email;

/// <summary>
/// Mails that a request should not wait for. This also keeps "forgot my password" equally fast
/// whether or not the address has an account.
/// </summary>
public sealed class MailQueue
{
    private readonly Channel<Mail> _mails = Channel.CreateBounded<Mail>(1000);

    public ChannelReader<Mail> Mails => _mails.Reader;

    public ValueTask AddAsync(Mail mail, CancellationToken cancellation) => _mails.Writer.WriteAsync(mail, cancellation);
}

internal sealed class MailQueueWorker(MailQueue queue, IServiceScopeFactory scopes, ILogger<MailQueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mail in queue.Mails.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IMailer>().SendAsync(mail, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "A mail could not be sent: {Subject}", mail.Subject);
            }
        }
    }
}
