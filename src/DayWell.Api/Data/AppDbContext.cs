using System.Text.Json;
using DayWell.Api.Accounts;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Events;
using DayWell.Api.Plans;
using DayWell.Api.Reminders;
using DayWell.Api.Tasks;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DayWell.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<AppUser, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<UserCalendar> Calendars => Set<UserCalendar>();

    public DbSet<CalendarEvent> Events => Set<CalendarEvent>();

    public DbSet<EventReminder> Reminders => Set<EventReminder>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<PlanBlock> Blocks => Set<PlanBlock>();

    public DbSet<PlanProposal> Proposals => Set<PlanProposal>();

    /// <summary>Keys that protect the session cookie. Kept here so a restart does not sign everyone out.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Throughout the project, DateTime is the user's wall clock and DateTimeOffset is a moment in time.
        configuration.Properties<DateTime>().HaveColumnType("timestamp without time zone");
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);

        model.Entity<AppUser>(user =>
        {
            user.ToTable("users");
            user.HasOne(u => u.Calendar).WithOne().HasForeignKey<UserCalendar>(c => c.UserId);
            user.HasIndex(u => u.CreatedAt).HasFilter("is_guest");
        });
        model.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        model.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        model.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        model.Entity<UserCalendar>(calendar =>
        {
            calendar.ToTable("user_calendars");
            calendar.HasKey(c => c.UserId);
            calendar.Property(c => c.TimeZoneId).HasMaxLength(64);
        });

        model.Entity<CalendarEvent>(calendarEvent =>
        {
            calendarEvent.ToTable("events", table => table.HasCheckConstraint("ck_events_end_after_start", "\"end\" > start"));
            calendarEvent.Property(e => e.Id).ValueGeneratedNever();
            calendarEvent.HasOne<AppUser>().WithMany().HasForeignKey(e => e.UserId);
            calendarEvent.Property(e => e.Title).HasMaxLength(Limits.TitleLength);
            calendarEvent.HasMany(e => e.Exceptions).WithOne().HasForeignKey(x => x.EventId);
        });

        model.Entity<EventException>(exception =>
        {
            exception.ToTable("event_exceptions");
            exception.HasKey(x => new { x.EventId, x.Date });
            exception.Property(x => x.Title).HasMaxLength(Limits.TitleLength);
        });

        model.Entity<EventReminder>(reminder =>
        {
            reminder.ToTable("event_reminders");
            reminder.HasKey(r => r.EventId);
            reminder.HasOne<CalendarEvent>().WithOne().HasForeignKey<EventReminder>(r => r.EventId);
            reminder.HasIndex(r => r.DueAt);
        });

        model.Entity<TaskItem>(task =>
        {
            task.ToTable("tasks", table => table.HasCheckConstraint("ck_tasks_minutes", "minutes > 0"));
            task.Property(t => t.Id).ValueGeneratedNever();
            task.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId);
            task.Property(t => t.Title).HasMaxLength(Limits.TitleLength);
        });

        model.Entity<PlanBlock>(block =>
        {
            block.ToTable("plan_blocks", table => table.HasCheckConstraint("ck_plan_blocks_end_after_start", "\"end\" > start"));
            block.Property(b => b.Id).ValueGeneratedNever();
            block.HasOne(b => b.Task).WithMany(t => t.Blocks).HasForeignKey(b => b.TaskId);
        });

        model.Entity<PlanProposal>(proposal =>
        {
            proposal.ToTable("plan_proposals");
            proposal.Property(p => p.Id).ValueGeneratedNever();
            proposal.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId);
            proposal.HasIndex(p => p.UserId).IsUnique();
            StoreAsJson(proposal.Property(p => p.Moves));
            StoreAsJson(proposal.Property(p => p.Blocks));
            StoreAsJson(proposal.Property(p => p.Previous));
        });
    }

    /// <summary>For lists that are only read and written as a whole.</summary>
    private static void StoreAsJson<T>(PropertyBuilder<List<T>> property) =>
        property.HasColumnType("jsonb").HasConversion(
            list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<List<T>>(json, JsonSerializerOptions.Default)!,
            new ValueComparer<List<T>>((a, b) => a!.SequenceEqual(b!), list => list.Count, list => list.ToList()));
}
