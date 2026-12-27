namespace DayWell.Api.Email;

public sealed record Mail(string To, string Subject, string Text, string Html);

public interface IMailer
{
    /// <summary>
    /// Throws if the mail could not be sent. HttpClient reports a timeout as a cancellation, so a caller that wants to know
    /// whether the server is stopping has to look at its own token and not at the type of the exception.
    /// </summary>
    Task SendAsync(Mail mail, CancellationToken cancellation);
}
