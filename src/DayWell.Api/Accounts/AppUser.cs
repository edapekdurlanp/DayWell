using DayWell.Api.Calendars;
using Microsoft.AspNetCore.Identity;

namespace DayWell.Api.Accounts;

public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Created by "try without signing up". Guests and their data are deleted after a day.</summary>
    public bool IsGuest { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public UserCalendar Calendar { get; init; } = null!;
}
