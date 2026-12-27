using System.Text.Json;
using DayWell.Api.Accounts;
using DayWell.Api.Devices;
using DayWell.Api.Reminders;
using DayWell.Core;
using DayWell.Core.Common;
using DayWell.Core.Events;
using DayWell.Core.Plans;
using DayWell.Core.Tasks;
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
    /// <summary>The column that says whose calendar a row belongs to. The calendar itself has no use for it.</summary>
    internal const string UserId = "UserId";

    public DbSet<UserCalendar> Calendars => Set<UserCalendar>();

    public DbSet<CalendarEvent> Events => Set<CalendarEvent>();

    public DbSet<EventReminder> Reminders => Set<EventReminder>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<PlanProposal> Proposals => Set<PlanProposal>();

    public DbSet<Device> Devices => Set<Device>();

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

        model.Entity<Device>(device =>
        {
            device.ToTable("devices");
            device.Property(d => d.Id).ValueGeneratedNever();
            device.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UserId);
            device.HasIndex(d => d.TokenHash).IsUnique();
        });

        model.Entity<UserCalendar>(calendar =>
        {
            calendar.ToTable("user_calendars");
            calendar.HasKey(c => c.UserId);
            calendar.Property(c => c.TimeZoneId).HasMaxLength(64);
            calendar.HasMany(c => c.Events).WithOne().HasForeignKey(UserId).IsRequired();
            calendar.HasMany(c => c.Tasks).WithOne().HasForeignKey(UserId).IsRequired();
            calendar.HasOne(c => c.Proposal).WithOne().HasForeignKey<PlanProposal>(UserId).IsRequired();
            calendar.Ignore(c => c.Settings);
            calendar.Ignore(c => c.TimeZone);
        });

        model.Entity<CalendarEvent>(calendarEvent =>
        {
            calendarEvent.ToTable("events", table => table.HasCheckConstraint("ck_events_end_after_start", "\"end\" > start"));
            calendarEvent.Property(e => e.Id).ValueGeneratedNever();
            calendarEvent.Property(e => e.Title).HasMaxLength(Limits.TitleLength);
            calendarEvent.HasMany(e => e.Exceptions).WithOne().HasForeignKey("EventId");
        });

        model.Entity<EventException>(exception =>
        {
            exception.ToTable("event_exceptions");
            exception.Property<Guid>("EventId");
            exception.HasKey("EventId", nameof(EventException.Date));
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
            task.Property(t => t.Title).HasMaxLength(Limits.TitleLength);
            task.HasMany(t => t.Blocks).WithOne().HasForeignKey("TaskId").IsRequired();
        });

        model.Entity<PlanBlock>(block =>
        {
            block.ToTable("plan_blocks", table => table.HasCheckConstraint("ck_plan_blocks_end_after_start", "\"end\" > start"));
            block.Property(b => b.Id).ValueGeneratedNever();
        });

        model.Entity<PlanProposal>(proposal =>
        {
            proposal.ToTable("plan_proposals");
            proposal.Property(p => p.Id).ValueGeneratedNever();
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
