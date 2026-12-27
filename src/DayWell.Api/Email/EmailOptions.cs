namespace DayWell.Api.Email;

public enum EmailProvider
{
    /// <summary>Nothing is sent.</summary>
    Log,
    Smtp,

    /// <summary>Sends over HTTPS with the script in mailer/Code.js, for hosts that block SMTP ports.</summary>
    GoogleScript,
}

public sealed class EmailOptions
{
    public EmailProvider Provider { get; init; }

    public string FromAddress { get; init; } = "";

    public string FromName { get; init; } = "DayWell";

    public string SmtpHost { get; init; } = "localhost";

    public int SmtpPort { get; init; } = 587;

    /// <summary>Only for a mail catcher on the same machine, which has no certificate.</summary>
    public bool SmtpAllowPlaintext { get; init; }

    public string? SmtpUser { get; init; }

    public string? SmtpPassword { get; init; }

    /// <summary>The address of the deployed script. It ends with "/exec".</summary>
    public string? GoogleScriptUrl { get; init; }

    public string? GoogleScriptSecret { get; init; }

    public bool IsComplete => Provider switch
    {
        EmailProvider.Smtp => FromAddress.Length > 0 && SmtpHost.Length > 0,
        EmailProvider.GoogleScript => !string.IsNullOrEmpty(GoogleScriptSecret)
            && Uri.TryCreate(GoogleScriptUrl, UriKind.Absolute, out var url) && url.AbsolutePath.EndsWith("/exec"),
        _ => true,
    };
}
