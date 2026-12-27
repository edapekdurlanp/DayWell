using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Data;

public static class CalendarQueries
{
    /// <summary>The events, tasks or proposals in this user's calendar.</summary>
    public static IQueryable<T> Of<T>(this IQueryable<T> items, Guid userId)
        where T : class =>
        items.Where(item => EF.Property<Guid>(item, AppDbContext.UserId) == userId);
}
