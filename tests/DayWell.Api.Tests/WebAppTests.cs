using System.Net;
using DayWell.Api.Tests.Support;
using Microsoft.AspNetCore.Hosting;

namespace DayWell.Api.Tests;

public sealed class WebAppTests(SiteApp app) : IClassFixture<SiteApp>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/?gun=2027-01-04")]
    [InlineData("/sifre-yenile?user=1&token=2")]
    [InlineData("/yanlis/yazilmis/adres")]
    public async Task Every_page_address_opens_the_web_app(string address)
    {
        using var response = await app.CreateClient().GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(SiteApp.Page, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());

        // After an update an old page would ask for files that are gone.
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Browsers_are_told_to_stay_on_https()
    {
        var client = app.CreateClient();
        client.BaseAddress = new Uri("https://daywell.test");

        using var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Contains("max-age=", response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/yok")]
    [InlineData("/yok.png")]
    [InlineData("/assets/yok.js")]
    public async Task What_does_not_exist_is_not_answered_with_the_page(string address)
    {
        using var response = await app.CreateClient().GetAsync(address, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>The web app is built separately, so a small page takes its place here.</summary>
public sealed class SiteApp(PostgresServer postgres) : DayWellApp(postgres)
{
    public const string Page = "<!doctype html><title>DayWell</title>";

    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("daywell-web");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        File.WriteAllText(Path.Combine(_webRoot.FullName, "index.html"), Page);
        builder.UseWebRoot(_webRoot.FullName);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _webRoot.Delete(recursive: true);
        }
    }
}
