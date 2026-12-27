using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using DayWell.Api.Data;
using DayWell.Api.Email;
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
    [InlineData(EmailProvider.Log, "", "", true)]
    [InlineData(EmailProvider.Smtp, "daywell@example.com", "", true)]
    [InlineData(EmailProvider.Smtp, "", "", false)]
    [InlineData(EmailProvider.Brevo, "daywell@example.com", "key", true)]
    [InlineData(EmailProvider.Brevo, "daywell@example.com", "", false)]
    public void Incomplete_mail_settings_are_noticed(EmailProvider provider, string from, string key, bool isComplete) =>
        Assert.Equal(isComplete, new EmailOptions { Provider = provider, FromAddress = from, BrevoApiKey = key }.IsComplete);

    [Theory]
    [InlineData("https://takvim.example.com/", "https://daywell.onrender.com", "https://takvim.example.com/?gun=2027-01-04")]
    [InlineData(null, "https://daywell.onrender.com", "https://daywell.onrender.com/?gun=2027-01-04")]
    [InlineData(null, null, "http://localhost:8080/?gun=2027-01-04")]
    public void Links_in_mails_lead_to_the_address_of_the_site(string? publicUrl, string? givenByRender, string link)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["PublicUrl"] = publicUrl, ["RENDER_EXTERNAL_URL"] = givenByRender })
            .Build();

        var mail = new MailTexts(configuration).Reminder("ada@example.com", "Ders", new(2027, 1, 4, 9, 0, 0), new(2027, 1, 4, 12, 0, 0));

        Assert.EndsWith(link, mail.Text.TrimEnd());
    }

    [Fact]
    public async Task Brevo_gets_the_mail_in_its_own_format()
    {
        var server = new RecordingHandler(HttpStatusCode.Created);
        var options = Options.Create(new EmailOptions { Provider = EmailProvider.Brevo, FromAddress = "daywell@example.com", BrevoApiKey = "gizli" });

        await new BrevoMailer(new HttpClient(server), options).SendAsync(
            new Mail("ada@example.com", "Hatırlatma", "metin", "<p>metin</p>"), TestContext.Current.CancellationToken);

        Assert.Equal("https://api.brevo.com/v3/smtp/email", server.Address);
        Assert.Equal("gizli", server.ApiKey);
        Assert.Equal("daywell@example.com", server.Body.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("ada@example.com", server.Body.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("Hatırlatma", server.Body.GetProperty("subject").GetString());
        Assert.Equal("<p>metin</p>", server.Body.GetProperty("htmlContent").GetString());
    }

    [Fact]
    public async Task A_refusal_by_Brevo_counts_as_a_failure()
    {
        var mailer = new BrevoMailer(new HttpClient(new RecordingHandler(HttpStatusCode.Unauthorized)), Options.Create(new EmailOptions { BrevoApiKey = "eski" }));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => mailer.SendAsync(new Mail("ada@example.com", "Konu", "metin", "metin"), TestContext.Current.CancellationToken));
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

    private sealed class RecordingLogger : ILogger<LogMailer>
    {
        public string Text { get; private set; } = "";

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Text += formatter(state, exception);
    }

    private sealed class RecordingHandler(HttpStatusCode answer) : HttpMessageHandler
    {
        public string? Address { get; private set; }

        public string? ApiKey { get; private set; }

        public JsonElement Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Address = request.RequestUri!.ToString();
            ApiKey = request.Headers.GetValues("api-key").Single();
            Body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            return new HttpResponseMessage(answer);
        }
    }
}
