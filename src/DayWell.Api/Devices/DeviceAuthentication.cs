using System.Security.Claims;
using System.Text.Encodings.Web;
using DayWell.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DayWell.Api.Devices;

/// <summary>Recognizes an app by the token it got when somebody signed in there.</summary>
public sealed class DeviceAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, AppDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Device";

    /// <summary>The claim that holds the id of the device.</summary>
    public const string DeviceClaim = "device";

    private const string Prefix = "Bearer ";

    /// <summary>An app nobody has opened for this long has to sign in again.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();

        if (!header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var hash = Device.Hash(header[Prefix.Length..]);
        var now = TimeProvider.GetUtcNow();
        var device = await db.Devices.SingleOrDefaultAsync(d => d.TokenHash == hash, Context.RequestAborted);

        if (device is null || device.LastUsedAt < now - Lifetime)
        {
            return AuthenticateResult.Fail("This device is not signed in.");
        }

        // The day is all that matters, and this way most requests do not have to write anything.
        if (device.LastUsedAt < now.AddDays(-1))
        {
            device.LastUsedAt = now;
            await db.SaveChangesAsync(Context.RequestAborted);
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, device.UserId.ToString()), new Claim(DeviceClaim, device.Id.ToString())],
            SchemeName);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
