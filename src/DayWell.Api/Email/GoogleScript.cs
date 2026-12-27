using System.Net.Mime;
using DayWell.Api.Common;
using DayWell.Api.Reminders;
using Microsoft.Extensions.Options;

namespace DayWell.Api.Email;

/// <summary>
/// Calls the script in mailer/Code.js, which runs in a Google account. It sends the mails and wakes this server up.
/// Free servers block the ports for mail, but not HTTPS.
/// </summary>
public sealed class GoogleScript(HttpClient http, IOptions<EmailOptions> options, SiteAddress site) : IMailer, IWakeUpCall
{
    /// <summary>Google needs some seconds to start a script that has not run for a while.</summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public Task SendAsync(Mail mail, CancellationToken cancellation) => CallAsync(
        new
        {
            secret = options.Value.GoogleScriptSecret,
            mail = new { to = mail.To, subject = mail.Subject, text = mail.Text, html = mail.Html, from = options.Value.FromName },
        },
        cancellation);

    public Task SetAsync(DateTimeOffset at, CancellationToken cancellation) => CallAsync(
        new { secret = options.Value.GoogleScriptSecret, wakeUp = new { at, url = $"{site}/health" } },
        cancellation);

    private async Task CallAsync<T>(T request, CancellationToken cancellation)
    {
        using var response = await http.PostAsJsonAsync(options.Value.GoogleScriptUrl, request, cancellation);
        response.EnsureSuccessStatusCode();

        // Google answers with the status 200 in any case. If the script may not be called, the answer is a page to sign in.
        var answer = response.Content.Headers.ContentType?.MediaType == MediaTypeNames.Application.Json
            ? await response.Content.ReadFromJsonAsync<Answer>(cancellation)
            : null;

        if (answer is not { Ok: true })
        {
            throw new HttpRequestException($"The Google script refused: {answer?.Error ?? "it is not deployed with access for anyone"}");
        }
    }

    private sealed record Answer(bool Ok, string? Error);
}
