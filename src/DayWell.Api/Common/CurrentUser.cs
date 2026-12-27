using System.Security.Claims;

namespace DayWell.Api.Common;

public static class CurrentUser
{
    public static Guid Id(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

/// <summary>The session is valid but its user no longer exists, for example a guest that was cleaned up.</summary>
public sealed class UserGoneException : Exception;
