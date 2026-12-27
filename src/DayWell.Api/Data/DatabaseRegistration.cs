using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Data;

public static class DatabaseRegistration
{
    public static void AddDatabase(this IHostApplicationBuilder builder)
    {
        var connection = builder.Configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Set ConnectionStrings:Database to a PostgreSQL connection string.");

        builder.Services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(ConnectionString.Normalize(connection))
            .UseSnakeCaseNamingConvention());
    }

    /// <summary>Brings the schema up to date before the first request. EF takes a lock, so several servers can start together.</summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
}
