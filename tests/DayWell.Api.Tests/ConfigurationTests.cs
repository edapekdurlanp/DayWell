using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Email;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace DayWell.Api.Tests;

public sealed class ConfigurationTests
{
    [Fact]
    public void A_database_address_is_translated()
    {
        var connection = new NpgsqlConnectionStringBuilder(
            ConnectionString.Normalize("postgresql://day%40well:p%3Aa%2Fss@db.example.com/calendar?sslmode=verify-full&channel_binding=require"));

        Assert.Equal("db.example.com", connection.Host);
        Assert.Equal(5432, connection.Port);
        Assert.Equal("calendar", connection.Database);
        Assert.Equal("day@well", connection.Username);
        Assert.Equal("p:a/ss", connection.Password);
        Assert.Equal(SslMode.VerifyFull, connection.SslMode);
    }

    [Theory]
    [InlineData("Host=localhost;Port=5433;Database=daywell;Username=daywell;Password=a:b/c")]
    [InlineData("Server=localhost;Database=daywell")]
    public void An_npgsql_connection_string_is_left_alone(string value) => Assert.Equal(value, ConnectionString.Normalize(value));

    [Theory]
    [InlineData("", false)]
    [InlineData("daywell@example.com", true)]
    public void A_mail_server_needs_a_sender(string from, bool isComplete) =>
        Assert.Equal(isComplete, new EmailOptions { Provider = EmailProvider.Smtp, FromAddress = from }.IsComplete);

    [Theory]
    [InlineData("https://script.google.com/macros/s/AKfycb/exec", "gizli", true)]
    [InlineData("https://script.google.com/macros/s/AKfycb/exec", "", false)]
    [InlineData("https://script.google.com/macros/s/AKfycb/dev", "gizli", false)]
    [InlineData("https://script.google.com/home/projects/1Abc/edit", "gizli", false)]
    [InlineData("script.google.com/macros/s/AKfycb/exec", "gizli", false)]
    [InlineData(null, "gizli", false)]
    public void The_Google_script_needs_its_address_and_a_secret(string? url, string secret, bool isComplete) => Assert.Equal(
        isComplete,
        new EmailOptions { Provider = EmailProvider.GoogleScript, GoogleScriptUrl = url, GoogleScriptSecret = secret }.IsComplete);

    [Theory]
    [InlineData("https://takvim.example.com/", "https://daywell.onrender.com", "https://takvim.example.com/?gun=2027-01-04")]
    [InlineData(null, "https://daywell.onrender.com", "https://daywell.onrender.com/?gun=2027-01-04")]
    [InlineData(null, null, "http://localhost:8080/?gun=2027-01-04")]
    public void Links_in_mails_lead_to_the_address_of_the_site(string? publicUrl, string? givenByRender, string link)
    {
        var mail = new MailTexts(Site(publicUrl, givenByRender)).Reminder("ada@example.com", "Ders", new(2027, 1, 4, 9, 0, 0), new(2027, 1, 4, 12, 0, 0));

        Assert.EndsWith(link, mail.Text.TrimEnd());
    }

    [Fact]
    public async Task The_Google_script_sends_mails_and_wakes_the_server_up()
    {
        await using var google = await FakeGoogle.StartAsync("""{"ok":true,"error":null}""");
        var script = google.Script;

        await script.SendAsync(new Mail("ada@example.com", "Hatırlatma", "metin", "<p>metin</p>"), TestContext.Current.CancellationToken);
        Assert.Equal(
            """{"secret":"gizli","mail":{"to":"ada@example.com","subject":"Hatırlatma","text":"metin","html":"<p>metin</p>","from":"DayWell"}}""",
            google.Request);

        await script.SetAsync(new DateTimeOffset(2027, 1, 4, 5, 52, 0, TimeSpan.Zero), TestContext.Current.CancellationToken);
        Assert.Equal(
            """{"secret":"gizli","wakeUp":{"at":"2027-01-04T05:52:00+00:00","url":"https://daywell.test/health"}}""",
            google.Request);
    }

    [Theory]
    [InlineData("""{"ok":false,"error":"daily limit reached"}""", "application/json", "daily limit reached")]
    [InlineData("<html>Sign in</html>", "text/html", "not deployed with access for anyone")]
    public async Task A_refusal_by_the_Google_script_counts_as_a_failure(string answer, string type, string reason)
    {
        await using var google = await FakeGoogle.StartAsync(answer, type);

        var failure = await Assert.ThrowsAsync<HttpRequestException>(
            () => google.Script.SendAsync(new Mail("ada@example.com", "Konu", "metin", "metin"), TestContext.Current.CancellationToken));

        Assert.Contains(reason, failure.Message);
    }

    [Fact]
    public async Task Mail_is_not_sent_over_an_open_connection()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var options = new EmailOptions
        {
            Provider = EmailProvider.Smtp,
            FromAddress = "daywell@example.com",
            SmtpHost = "127.0.0.1",
            SmtpPort = ((IPEndPoint)server.LocalEndpoint).Port,
        };

        var sending = new SmtpMailer(Options.Create(options)).SendAsync(
            new Mail("ada@example.com", "Konu", "metin", "metin"), TestContext.Current.CancellationToken);

        // A server that greets politely but does not offer encryption.
        using var connection = await server.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using var writer = new StreamWriter(connection.GetStream()) { AutoFlush = true, NewLine = "\r\n" };
        using var reader = new StreamReader(connection.GetStream());
        await writer.WriteLineAsync("220 test");
        Assert.StartsWith("EHLO", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        await writer.WriteLineAsync("250 test");

        await Assert.ThrowsAsync<NotSupportedException>(() => sending);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task Links_from_mails_only_reach_the_log_during_development(string environment, bool isLogged)
    {
        var log = new RecordingLogger();
        var mailer = new LogMailer(log, new HostingEnvironment { EnvironmentName = environment });

        await mailer.SendAsync(
            new Mail("ada@example.com", "Yeni şifre belirle", "https://daywell.test/sifre-yenile?token=gizli", ""), TestContext.Current.CancellationToken);

        Assert.Equal(isLogged, log.Text.Contains("token=gizli"));
        Assert.Equal(isLogged, log.Text.Contains("ada@example.com"));
        Assert.NotEmpty(log.Text);
    }

    private static SiteAddress Site(string? publicUrl, string? givenByRender = null) => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["PublicUrl"] = publicUrl, ["RENDER_EXTERNAL_URL"] = givenByRender })
        .Build());

    private sealed class RecordingLogger : ILogger<LogMailer>
    {
        public string Text { get; private set; } = "";

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Text += formatter(state, exception);
    }

    /// <summary>Behaves like a deployed script: the answer waits at another address.</summary>
    private sealed class FakeGoogle(WebApplication server) : IAsyncDisposable
    {
        public string? Request { get; private set; }

        public GoogleScript Script => new(
            new HttpClient(),
            Options.Create(new EmailOptions { GoogleScriptUrl = $"{server.Urls.Single()}/macros/s/1/exec", GoogleScriptSecret = "gizli" }),
            Site("https://daywell.test"));

        public static async Task<FakeGoogle> StartAsync(string answer, string type = "application/json")
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            var google = new FakeGoogle(builder.Build());
            await google.ListenAsync(answer, type);
            return google;
        }

        public ValueTask DisposeAsync() => server.DisposeAsync();

        private Task ListenAsync(string answer, string type)
        {
            server.MapPost("/macros/s/1/exec", async (HttpRequest request) =>
            {
                using var reader = new StreamReader(request.Body);
                Request = Regex.Unescape(await reader.ReadToEndAsync());
                return Results.Redirect("/macros/echo");
            });
            server.MapGet("/macros/echo", () => Results.Text(answer, type));
            return server.StartAsync(TestContext.Current.CancellationToken);
        }
    }
}
