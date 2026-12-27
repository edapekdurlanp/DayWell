namespace DayWell.Api.Reminders;

public static class ReminderRegistration
{
    public static void AddReminders(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ReminderSignal>();
        builder.Services.AddScoped<ReminderSchedule>();
        builder.Services.AddScoped<ReminderSender>();
        builder.Services.AddHostedService<ReminderWorker>();
    }
}
