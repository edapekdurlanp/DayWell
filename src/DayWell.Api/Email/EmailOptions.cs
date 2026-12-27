namespace DayWell.Api.Email;

public enum EmailProvider
{
    /// <summary>Writes mails to the log. Nothing is sent.</summary>
    Log,
    Smtp,

    /// <summary>Sends over HTTPS, for hosts that block SMTP ports.</summary>
    Brevo,
}

public sealed class EmailOptions
{
    public EmailProvider Provider { get; init; }

    public string FromAddress { get; init; } = "";

    public string FromName { get; init; } = "DayWell";

    public string SmtpHost { get; init; } = "localhost";

    public int SmtpPort { get; init; } = 1025;

    public string? SmtpUser { get; init; }

    public string? SmtpPassword { get; init; }

    public string? BrevoApiKey { get; init; }

    public bool IsComplete => Provider switch
    {
        EmailProvider.Smtp => FromAddress.Length > 0 && SmtpHost.Length > 0,
        EmailProvider.Brevo => FromAddress.Length > 0 && !string.IsNullOrEmpty(BrevoApiKey),
        _ => true,
    };
}
