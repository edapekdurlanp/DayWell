using DayWell.Core;
using DayWell.Core.Devices;
using DayWell.Core.Events;
using DayWell.Core.Tasks;
using DayWell.Planning;

namespace DayWell.Api.Accounts;

/// <summary>
/// The calendar a guest starts with. Tomorrow is the day to look at: a task is split around an appointment,
/// and there is an hour that a new meeting can take away from it.
/// </summary>
internal static class DemoData
{
    public static CalendarSnapshot For(UserCalendar calendar, Change change)
    {
        var today = DateOnly.FromDateTime(calendar.LocalTime(change.At));

        DateTime At(int day, double hour) => today.AddDays(day).ToDateTime(TimeOnly.MinValue).AddHours(hour);

        EventData Once(string title, int day, double from, double to, int? reminder = null) =>
            new(change.NewId(), new EventRequest(title, At(day, from), At(day, to), null, reminder), []);

        EventData EveryWeek(string title, int day, double from, double to) =>
            new(change.NewId(), new EventRequest(title, At(day - 35, from), At(day - 35, to), new Repeat(Frequency.Weekly), null), []);

        TaskData Task(string title, int deadline, Priority priority, params (int Day, double From, double To)[] blocks) => new(
            change.NewId(),
            new TaskRequest(title, (int)blocks.Sum(block => (block.To - block.From) * 60), today.AddDays(deadline), priority),
            CreatedAt: change.At,
            CompletedAt: deadline < 0 ? change.At.AddDays(deadline) : null,
            [.. blocks.Select(block => new BlockData(change.NewId(), At(block.Day, block.From), At(block.Day, block.To), IsPinned: false))]);

        return new CalendarSnapshot(
            calendar.Settings,
            [
                EveryWeek("Ders", 1, 9, 12),
                EveryWeek("Toplantı", 3, 16, 17),
                EveryWeek("Yüzme", 5, 19, 20.5),

                Once("Dişçi", 1, 15, 16, reminder: 60),
                Once("Sinema", 6, 19.5, 21.5),
                Once("Kahvaltı", 11, 10, 11.5),
                Once("Konser", 16, 20, 22, reminder: 180),
                Once("Akşam yemeği", -9, 19.5, 21),
                Once("Sergi", -16, 14, 16),
            ],
            [
                Task("Rapor", 4, Priority.High, (1, 13, 15), (1, 16, 17)),
                Task("Spor", 3, Priority.Normal, (1, 17, 18)),
                Task("Sunum", 6, Priority.High, (3, 9, 11)),
                Task("Alışveriş", 6, Priority.Normal, (6, 13, 14)),
                Task("Kitap", 9, Priority.Low, (8, 13, 13.75)),
                Task("Spor", 10, Priority.Normal, (10, 17, 18)),

                Task("Bütçe", -1, Priority.Normal, (-1, 10, 11.5)),
                Task("Spor", -3, Priority.Normal, (-3, 17, 18)),
                Task("Kitap", -5, Priority.Low, (-5, 14, 14.75)),
                Task("Sunum", -8, Priority.High, (-8, 10, 12)),
                Task("Spor", -11, Priority.Normal, (-11, 17, 18)),
                Task("Rapor", -13, Priority.High, (-13, 13, 15)),
                Task("Alışveriş", -15, Priority.Normal, (-15, 14, 15)),
                Task("Spor", -18, Priority.Normal, (-18, 17, 18)),
                Task("Kitap", -20, Priority.Low, (-20, 13, 13.75)),
                Task("Rapor", -23, Priority.High, (-23, 9, 11)),
            ]);
    }
}
