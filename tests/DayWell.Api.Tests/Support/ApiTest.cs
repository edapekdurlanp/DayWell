namespace DayWell.Api.Tests.Support;

/// <summary>Every test starts on Monday, 4 January 2027, at 08:00.</summary>
public abstract class ApiTest : IClassFixture<DayWellApp>
{
    protected ApiTest(DayWellApp app)
    {
        App = app;
        App.Clock.Now = DayWellApp.MondayMorning;
        App.Mailer.Sent.Clear();
        App.Mailer.IsBroken = false;
        App.Mailer.Delay = TimeSpan.Zero;
        App.TakeQueuedMails();
    }

    protected DayWellApp App { get; }

    /// <summary>Sets the wall clock in Istanbul, for example "05 14:30" for Tuesday afternoon.</summary>
    protected void ItIsNow(string time) => App.Clock.Now = new DateTimeOffset(TestUser.Time(time), TimeSpan.FromHours(3)).ToUniversalTime();
}
