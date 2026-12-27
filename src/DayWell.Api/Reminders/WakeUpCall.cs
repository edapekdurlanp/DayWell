namespace DayWell.Api.Reminders;

/// <summary>Somebody outside who can call this server. A free server falls asleep when nobody visits it, and then sends no reminders.</summary>
public interface IWakeUpCall
{
    /// <summary>Asks to be called at this time. It replaces the time that was asked for before.</summary>
    Task SetAsync(DateTimeOffset at, CancellationToken cancellation);
}
