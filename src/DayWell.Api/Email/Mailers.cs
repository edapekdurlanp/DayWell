using DayWell.Api.Reminders;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace DayWell.Api.Email;

/// <summary>Sends nothing. During development the mail is written to the log, so that its link can be opened.</summary>
public sealed class LogMailer(ILogger<LogMailer> logger, IHostEnvironment environment) : IMailer
{
    public Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        // Mails contain addresses and links that work like a password. They do not belong in the log of a real server.
        if (environment.IsDevelopment())
        {
            logger.LogInformation("Mail to {To}: {Subject}\n{Text}", mail.To, mail.Subject, mail.Text);
        }
        else
        {
            logger.LogWarning("No mail provider is configured, so a mail was not sent");
        }

        return Task.CompletedTask;
    }
}

public sealed class SmtpMailer(IOptions<EmailOptions> options) : IMailer
{
    /// <summary>A reminder stays locked while its mail goes out, so a server that does not answer must not hold it for long.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        var settings = options.Value;

        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html }.ToMessageBody();

        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
        await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort, Encryption(settings), cancellation);

        if (!string.IsNullOrEmpty(settings.SmtpUser))
        {
            await client.AuthenticateAsync(settings.SmtpUser, settings.SmtpPassword ?? "", cancellation);
        }

        await client.SendAsync(new SendRequest(message), cancellation);
        await client.DisconnectAsync(quit: true, cancellation);
    }

    /// <summary>Fails instead of falling back to an open connection, unless the settings allow that.</summary>
    private static SecureSocketOptions Encryption(EmailOptions settings) => settings switch
    {
        { SmtpAllowPlaintext: true } => SecureSocketOptions.StartTlsWhenAvailable,
        { SmtpPort: 465 } => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTls,
    };
}

public static class MailerRegistration
{
    public static void AddEmail(this IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection("Email");

        builder.Services.AddOptions<EmailOptions>()
            .Bind(section)
            .Validate(
                options => options.IsComplete,
                "The Email settings are incomplete. Smtp needs FromAddress and SmtpHost. "
                + "GoogleScript needs GoogleScriptSecret and GoogleScriptUrl, which ends with /exec.")
            .ValidateOnStart();

        switch (section.GetValue<EmailProvider>(nameof(EmailOptions.Provider)))
        {
            case EmailProvider.Smtp:
                builder.Services.AddTransient<IMailer, SmtpMailer>();
                break;
            case EmailProvider.GoogleScript:
                builder.Services.AddHttpClient<GoogleScript>(client => client.Timeout = GoogleScript.Timeout).RemoveAllLoggers();
                builder.Services.AddTransient<IMailer>(services => services.GetRequiredService<GoogleScript>());
                builder.Services.AddTransient<IWakeUpCall>(services => services.GetRequiredService<GoogleScript>());
                break;
            default:
                builder.Services.AddTransient<IMailer, LogMailer>();
                break;
        }

        builder.Services.AddSingleton<MailQueue>();
        builder.Services.AddSingleton<MailTexts>();
        builder.Services.AddHostedService<MailQueueWorker>();
    }
}
