using System.Globalization;
using System.Net;
using DayWell.Api.Accounts;
using Microsoft.AspNetCore.WebUtilities;

namespace DayWell.Api.Email;

/// <summary>The mails DayWell sends. Like the rest of the interface, they are in Turkish.</summary>
public sealed class MailTexts(IConfiguration configuration)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // Never built from the request's Host header: a forged one would send reset links to another site.
    // The second name is the one under which Render tells a service its own address.
    private readonly string _site =
        (configuration["PublicUrl"] ?? configuration["RENDER_EXTERNAL_URL"] ?? "http://localhost:8080").TrimEnd('/');

    public Mail ConfirmEmail(AppUser user, string token) => Create(
        user.Email!,
        "E-posta adresini onayla",
        "DayWell hesabın hazır. Hatırlatmaların bu adrese gelebilmesi için adresini onayla.",
        "Adresimi onayla",
        Link("eposta-onay", user, token));

    public Mail ResetPassword(AppUser user, string token) => Create(
        user.Email!,
        "Yeni şifre belirle",
        "Yeni bir şifre belirlemek için aşağıdaki bağlantıyı aç. Bu isteği sen yapmadıysan bir şey yapmana gerek yok.",
        "Yeni şifre belirle",
        Link("sifre-yenile", user, token));

    public Mail Reminder(string email, string title, DateTime start, DateTime end) => Create(
        email,
        $"Hatırlatma: {title}, {start.ToString("HH:mm", Turkish)}",
        $"{title}\n{start.ToString("d MMMM dddd HH:mm", Turkish)} - {end.ToString("HH:mm", Turkish)}",
        "Takvimi aç",
        $"{_site}/?gun={start:yyyy-MM-dd}");

    private string Link(string page, AppUser user, string token) =>
        QueryHelpers.AddQueryString($"{_site}/{page}", new Dictionary<string, string?> { ["user"] = user.Id.ToString(), ["token"] = token });

    private static Mail Create(string to, string subject, string text, string action, string link)
    {
        var paragraphs = WebUtility.HtmlEncode(text).Replace("\n", "<br>");
        var html = $"""
            <!doctype html>
            <html lang="tr">
            <body style="margin:0;padding:32px 16px;background:#dcf0f8;font-family:Arial,sans-serif;color:#17181c">
            <div style="max-width:440px;margin:0 auto;padding:28px;background:#fdfdfb;border-radius:12px">
            <p style="margin:0 0 20px;font-size:20px;font-weight:bold">DayWell</p>
            <p style="margin:0 0 24px;font-size:16px;line-height:1.5">{paragraphs}</p>
            <a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;padding:13px 18px;border-radius:9px;background:#17181c;color:#ffffff;font-weight:bold;text-decoration:none">{action}</a>
            </div>
            </body>
            </html>
            """;

        return new Mail(to, subject, $"{text}\n\n{action}: {link}", html);
    }
}
