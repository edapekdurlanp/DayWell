using DayWell.Api.Calendars;
using DayWell.Api.Data;
using DayWell.Api.Events;
using DayWell.Api.Tasks;
using DayWell.Planning;

namespace DayWell.Api.Accounts;

/// <summary>
/// The calendar a guest starts with. Tomorrow is the day to look at: a task is split around an appointment,
/// and there is an hour that a new meeting can take away from it.
/// </summary>
internal static class DemoData
{
    public static void AddTo(AppDbContext db, UserCalendar calendar, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(calendar.Now(clock));

        DateTime At(int day, double hour) => today.AddDays(day).ToDateTime(TimeOnly.MinValue).AddHours(hour);

        void Once(string title, int day, double from, double to, int? reminder = null) =>
            db.Events.Add(new CalendarEvent
            {
                UserId = calendar.UserId,
                Title = title,
                Start = At(day, from),
                End = At(day, to),
                ReminderMinutes = reminder,
            });

        void EveryWeek(string title, int day, double from, double to) =>
            db.Events.Add(new CalendarEvent
            {
                UserId = calendar.UserId,
                Title = title,
                Start = At(day - 35, from),
                End = At(day - 35, to),
                Frequency = Frequency.Weekly,
            });

        void Task(string title, int deadline, Priority priority, params (int Day, double From, double To)[] blocks)
        {
            var isDone = deadline < 0;
            var task = new TaskItem
            {
                UserId = calendar.UserId,
                Title = title,
                Minutes = (int)blocks.Sum(block => (block.To - block.From) * 60),
                Deadline = today.AddDays(deadline),
                Priority = priority,
                CreatedAt = clock.GetUtcNow(),
                CompletedAt = isDone ? clock.GetUtcNow().AddDays(deadline) : null,
            };

            task.Blocks.AddRange(blocks.Select(block => new PlanBlock { TaskId = task.Id, Start = At(block.Day, block.From), End = At(block.Day, block.To) }));
            db.Tasks.Add(task);
        }

        EveryWeek("Ders", 1, 9, 12);
        EveryWeek("Toplantı", 3, 16, 17);
        EveryWeek("Yüzme", 5, 19, 20.5);

        Once("Dişçi", 1, 15, 16, reminder: 60);
        Once("Sinema", 6, 19.5, 21.5);
        Once("Kahvaltı", 11, 10, 11.5);
        Once("Konser", 16, 20, 22, reminder: 180);
        Once("Akşam yemeği", -9, 19.5, 21);
        Once("Sergi", -16, 14, 16);

        Task("Rapor", 4, Priority.High, (1, 13, 15), (1, 16, 17));
        Task("Spor", 3, Priority.Normal, (1, 17, 18));
        Task("Sunum", 6, Priority.High, (3, 9, 11));
        Task("Alışveriş", 6, Priority.Normal, (6, 13, 14));
        Task("Kitap", 9, Priority.Low, (8, 13, 13.75));
        Task("Spor", 10, Priority.Normal, (10, 17, 18));

        Task("Bütçe", -1, Priority.Normal, (-1, 10, 11.5));
        Task("Spor", -3, Priority.Normal, (-3, 17, 18));
        Task("Kitap", -5, Priority.Low, (-5, 14, 14.75));
        Task("Sunum", -8, Priority.High, (-8, 10, 12));
        Task("Spor", -11, Priority.Normal, (-11, 17, 18));
        Task("Rapor", -13, Priority.High, (-13, 13, 15));
        Task("Alışveriş", -15, Priority.Normal, (-15, 14, 15));
        Task("Spor", -18, Priority.Normal, (-18, 17, 18));
        Task("Kitap", -20, Priority.Low, (-20, 13, 13.75));
        Task("Rapor", -23, Priority.High, (-23, 9, 11));
    }
}
