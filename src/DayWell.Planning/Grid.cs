namespace DayWell.Planning;

/// <summary>Rounds times to the quarter hours on which blocks begin and end.</summary>
internal static class Grid
{
    private const long Step = Planner.GridMinutes * TimeSpan.TicksPerMinute;

    public static DateTime Down(DateTime time) => time.AddTicks(-(time.Ticks % Step));

    public static DateTime Up(DateTime time) => Down(time.AddTicks(Step - 1));
}
