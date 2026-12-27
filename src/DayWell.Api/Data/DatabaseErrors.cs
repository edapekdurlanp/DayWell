using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DayWell.Api.Data;

public static class DatabaseErrors
{
    /// <summary>Whether something with the same key exists already.</summary>
    public static bool IsDuplicate(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
