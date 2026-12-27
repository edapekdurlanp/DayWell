namespace DayWell.Api.Email;

public sealed record Mail(string To, string Subject, string Text, string Html);

public interface IMailer
{
    Task SendAsync(Mail mail, CancellationToken cancellation);
}
