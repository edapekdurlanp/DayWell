using System.Net;
using DayWell.Api.Tests.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DayWell.Api.Tests;

public sealed class SecurityTests(DayWellApp app) : ApiTest(app)
{
    [Fact]
    public void Only_the_ways_to_get_a_session_are_open_to_everyone()
    {
        var open = App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("/api/") && endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .Where(path => !path.Contains('*'))
            .Order();

        Assert.Equal(
            [
                "/api/account/confirm-email",
                "/api/account/demo",
                "/api/account/forgot-password",
                "/api/account/login",
                "/api/account/logout",
                "/api/account/register",
                "/api/account/reset-password",
                "/api/devices",
                "/api/session",
            ],
            open);
    }

    [Theory]
    [InlineData("GET", "/api/settings")]
    [InlineData("GET", "/api/calendar?from=2027-01-01&to=2027-01-31")]
    [InlineData("PUT", "/api/tasks/00000000-0000-0000-0000-000000000000/completion")]
    [InlineData("DELETE", "/api/blocks/00000000-0000-0000-0000-000000000000")]
    [InlineData("GET", "/api/proposal")]
    public async Task Without_a_session_the_answer_is_401_and_not_a_redirect(string method, string path)
    {
        var nobody = new TestUser(App.CreateClient(), "");

        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await nobody.FailAsync(new HttpMethod(method), path));
    }

    [Fact]
    public async Task Requests_that_miss_the_api_get_a_fitting_answer_in_json()
    {
        var user = await TestUser.RegisterAsync(App);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), await user.FailAsync(HttpMethod.Get, "/api/yok"));
        Assert.Equal((HttpStatusCode.BadRequest, "invalid_request"), await user.FailAsync(HttpMethod.Post, "/api/events"));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await user.FailAsync(HttpMethod.Patch, "/api/tasks")).Status);
    }

    [Fact]
    public async Task The_session_cookie_is_out_of_reach_for_scripts_and_other_sites()
    {
        using var response = await App.CreateClient().PostAsync("/api/account/demo", System.Net.Http.Json.JsonContent.Create(new { }), TestContext.Current.CancellationToken);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("daywell=", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }
}

public sealed class RateLimitTests(StrictApp app) : IClassFixture<StrictApp>
{
    [Fact]
    public async Task Passwords_cannot_be_tried_without_end()
    {
        var client = new TestUser(app.CreateClient(), "");
        var request = new { email = "kimse@example.com", password = "yanlis parola" };

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.FailAsync(HttpMethod.Post, "/api/account/login", request)).Status);
        }

        Assert.Equal(
            (HttpStatusCode.TooManyRequests, "too_many_requests"),
            await client.FailAsync(HttpMethod.Post, "/api/account/login", request));
    }
}

public sealed class ProxyTests(ProxiedApp app) : IClassFixture<ProxiedApp>
{
    [Fact]
    public async Task Every_visitor_behind_the_proxy_has_a_limit_of_their_own()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(visitor: "203.0.113.1"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(visitor: "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(visitor: "203.0.113.1", claimed: "198.51.100.7"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(visitor: "203.0.113.2"));
    }

    /// <param name="claimed">An address that the visitor made up.</param>
    private async Task<HttpStatusCode> LoginAsync(string visitor, string claimed = "")
    {
        // Cloudflare writes the first header itself. The second one only gets longer on its way:
        // it starts with what the visitor sent and ends with an address of Cloudflare.
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", visitor);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", [claimed, visitor, "172.71.0.1"]);

        var answer = await new TestUser(client, "").FailAsync(
            HttpMethod.Post, "/api/account/login", new { email = "kimse@example.com", password = "yanlis parola" });
        return answer.Status;
    }
}

public class StrictApp(PostgresServer postgres) : DayWellApp(postgres)
{
    protected override int CredentialsPerMinute => 3;
}

/// <summary>Configured as in render.yaml.</summary>
public sealed class ProxiedApp(PostgresServer postgres) : StrictApp(postgres)
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ForwardedHeaders_Enabled", "true");
        builder.UseSetting("ForwardedHeaders:ForwardedForHeaderName", "CF-Connecting-IP");
    }
}
