using DayWell.Api.Accounts;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Devices;
using DayWell.Api.Email;
using DayWell.Api.Events;
using DayWell.Api.Plans;
using DayWell.Api.Reminders;
using DayWell.Api.Tasks;

var builder = WebApplication.CreateBuilder(args);

builder.AddDatabase();
builder.AddAccounts();
builder.AddEmail();
builder.AddReminders();
builder.AddApiConventions();
builder.AddApiDocument();
builder.AddRateLimits();
builder.AddAppOrigins();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SiteAddress>();
builder.Services.AddScoped<CalendarWriter>();

if (builder.Environment.IsProduction())
{
    builder.Services.AddHostedService<WarmUp>();
}

var app = builder.Build();

await app.MigrateDatabaseAsync();

app.UseExceptionHandler();
app.UseHsts();
app.UseStatusCodePages();
app.UseSecurityHeaders();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapApi();
api.MapAccounts();
api.MapSettings();
api.MapCalendar();
api.MapEvents();
api.MapTasks();
api.MapBlocks();
api.MapProposals();
api.MapDevices();

// Does not ask the database, so a monitor that calls it does not keep a sleeping database awake.
app.MapGet("/health", () => "ok").ExcludeFromDescription();
app.MapApiDocument();
app.MapWebApp();

app.Run();
