namespace DayWell.Api.Tests.Support;

/// <summary>Where a calendar is kept: on the server, or in an app that has no connection.</summary>
public interface ICalendarPlace
{
    TestClock Clock { get; }

    Task<TestUser> NewUserAsync();
}

/// <summary>
/// Something a calendar has to do in the same way wherever it is kept. The tests are written once, and two classes
/// run them in both places. Every test starts on Monday, 4 January 2027, at 08:00.
/// </summary>
public abstract class CalendarTest
{
    private readonly ICalendarPlace _place;

    protected CalendarTest(ICalendarPlace place)
    {
        _place = place;
        _place.Clock.Now = DayWellApp.MondayMorning;
    }

    protected Task<TestUser> NewUserAsync() => _place.NewUserAsync();

    /// <summary>Sets the wall clock in Istanbul, for example "05 14:30" for Tuesday afternoon.</summary>
    protected void ItIsNow(string time) => _place.Clock.SetTo(time);
}
