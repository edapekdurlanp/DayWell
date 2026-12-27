namespace DayWell.Api.Common;

/// <summary>
/// The address of this server, as people see it. It is never taken from a request's Host header:
/// a forged one would put a link to another site into a mail.
/// </summary>
public sealed class SiteAddress(IConfiguration configuration)
{
    // The second name is the one under which Render tells a service its own address.
    private readonly string _value =
        (configuration["PublicUrl"] ?? configuration["RENDER_EXTERNAL_URL"] ?? "http://localhost:8080").TrimEnd('/');

    public override string ToString() => _value;
}
