using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace DayWell.Api.Email;

internal sealed class LogMailer(ILogger<LogMailer> logger) : IMailer
{
    public Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        logger.LogInformation("Mail to {To}: {Subject}\n{Text}", mail.To, mail.Subject, mail.Text);
        return Task.CompletedTask;
    }
}

internal sealed class SmtpMailer(IOptions<EmailOptions> options) : IMailer
{
    /// <summary>A reminder stays locked while its mail goes out, so a server that does not answer must not hold it for long.</summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        var settings = options.Value;

        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html }.ToMessageBody();

        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
        await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort, SecureSocketOptions.StartTlsWhenAvailable, cancellation);

        if (!string.IsNullOrEmpty(settings.SmtpUser))
        {
            await client.AuthenticateAsync(settings.SmtpUser, settings.SmtpPassword ?? "", cancellation);
        }

        await client.SendAsync(new SendRequest(message), cancellation);
        await client.DisconnectAsync(quit: true, cancellation);
    }
}

/// <summary>https://developers.brevo.com/reference/send-transac-email</summary>
public sealed class BrevoMailer(HttpClient http, IOptions<EmailOptions> options) : IMailer
{
    public async Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        var settings = options.Value;

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", settings.BrevoApiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { name = settings.FromName, email = settings.FromAddress },
            to = new[] { new { email = mail.To } },
            subject = mail.Subject,
            htmlContent = mail.Html,
        });

        using var response = await http.SendAsync(request, cancellation);
        response.EnsureSuccessStatusCode();
    }
}

public static class MailerRegistration
{
    public static void AddEmail(this IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection("Email");

        builder.Services.AddOptions<EmailOptions>()
            .Bind(section)
            .Validate(options => options.IsComplete, "The Email settings are incomplete: the chosen provider needs a sender address and its own settings.")
            .ValidateOnStart();

        switch (section.GetValue<EmailProvider>(nameof(EmailOptions.Provider)))
        {
            case EmailProvider.Smtp:
                builder.Services.AddTransient<IMailer, SmtpMailer>();
                break;
            case EmailProvider.Brevo:
                builder.Services.AddHttpClient<IMailer, BrevoMailer>(client => client.Timeout = SmtpMailer.Timeout);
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
