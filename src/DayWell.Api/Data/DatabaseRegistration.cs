using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace DayWell.Api.Data;

public static class DatabaseRegistration
{
    public static void AddDatabase(this IHostApplicationBuilder builder)
    {
        var connection = builder.Configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Database to a PostgreSQL connection string.");

        builder.Services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(ConnectionString.Normalize(connection), npgsql => npgsql.ConfigureDataSource(source =>
            {
                // Nobody signs in to the database with Kerberos, and the small container image does not have it.
                source.ConnectionStringBuilder.GssEncryptionMode = GssEncryptionMode.Disable;

                // Neon suspends an unused database after five minutes and drops its connections. The pool has to give them up
                // earlier (after one to two minutes), or the next request would get a dead one.
                source.ConnectionStringBuilder.ConnectionIdleLifetime = 60;
            }))
            .UseSnakeCaseNamingConvention());
    }

    /// <summary>Brings the schema up to date before the first request. EF takes a lock, so several servers can start together.</summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;

        // EF looks for its table of migrations by reading it. In a new database that fails, which is harmless but fills the log
        // of the very first start with errors.
        await database.GetService<IHistoryRepository>().CreateIfNotExistsAsync();

        // Asking first is much cheaper than MigrateAsync, which compares the whole model even if there is nothing to do.
        if ((await database.GetPendingMigrationsAsync()).Any())
        {
            await database.MigrateAsync();
        }
    }
}
