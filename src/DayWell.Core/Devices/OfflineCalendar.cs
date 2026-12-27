namespace DayWell.Core.Devices;

/// <summary>
/// The calendar in an app. It answers the same requests as the server, so it can be used without a connection
/// and without an account. If there is an account, it remembers what the server still has to be told.
/// </summary>
public sealed class OfflineCalendar
{
    private readonly TimeProvider _clock;
    private readonly List<Operation> _pending;
    private UserCalendar _calendar;
    private bool _hasAccount;
    private long? _version;
    private long _lastOperation;
    private long _lastNumber;

    private OfflineCalendar(State state, TimeProvider clock)
    {
        _clock = clock;
        _calendar = state.Calendar.ToCalendar();
        _hasAccount = state.HasAccount;
        _version = state.Version;
        _lastOperation = state.LastOperation;
        _lastNumber = state.LastNumber;
        _pending = [.. state.Pending];
    }

    /// <summary>How many changes the server does not know yet.</summary>
    public int Pending => _pending.Count;

    public static OfflineCalendar Empty(string timeZone, TimeProvider clock)
    {
        var calendar = new UserCalendar { TimeZoneId = timeZone };
        return new OfflineCalendar(
            new State(CalendarSnapshot.Of(calendar), HasAccount: false, Version: null, LastOperation: 0, LastNumber: 0, []), clock);
    }

    /// <param name="saved">What <see cref="Save"/> returned.</param>
    public static OfflineCalendar Open(string saved, TimeProvider clock) => new(CalendarJson.Read<State>(saved), clock);

    public string Save() =>
        CalendarJson.Write(new State(CalendarSnapshot.Of(_calendar), _hasAccount, _version, _lastOperation, _lastNumber, _pending));

    /// <summary>Answers a request. Says as well whether the calendar is a different one now and has to be saved.</summary>
    public (Reply Reply, bool HasChanged) Handle(Request request)
    {
        var id = Guid.CreateVersion7(_clock.GetUtcNow());
        var change = _calendar.NewChange(id, _clock.GetUtcNow());
        var version = _calendar.Version;

        var reply = CalendarApi.Handle(_calendar, request, change);
        var hasChanged = _calendar.Version != version;

        if (hasChanged && _hasAccount)
        {
            _pending.Add(new Operation(NextNumber(), id, change.At, request.Method, request.Path, request.Body, reply.Status));
        }

        return (reply, hasChanged);
    }

    /// <summary>From now on the calendar belongs to an account. What is already in it is handed over with the next request.</summary>
    public void Connect()
    {
        _hasAccount = true;
        _version = null;
        _lastOperation = 0;
        _pending.Clear();

        if (_calendar.Events.Count > 0 || _calendar.Tasks.Count > 0)
        {
            var now = _clock.GetUtcNow();
            var everything = CalendarJson.WriteElement(CalendarSnapshot.Of(_calendar) with { Proposal = null });
            _pending.Add(new Operation(NextNumber(), Guid.CreateVersion7(now), now, "POST", "/import", everything, Status: 204));
        }
    }

    /// <summary>What to send to the server, a <see cref="SyncRequest"/> as JSON.</summary>
    public string NextSync() =>
        CalendarJson.Write(new SyncRequest(_version, _lastOperation, [.. _pending.Take(SyncRequest.MaxOperations)]));

    /// <summary>Takes over the calendar of the server, which includes the operations that were sent.</summary>
    /// <param name="answer">A <see cref="SyncResponse"/> as JSON.</param>
    /// <returns>How many of the operations were not possible any more.</returns>
    public int Merge(string answer)
    {
        var (version, lastOperation, calendar, rejected) = CalendarJson.Read<SyncResponse>(answer);
        _pending.RemoveAll(operation => operation.Number <= lastOperation);
        _lastOperation = lastOperation;

        // If somebody went on working in the meantime, the calendar will come with the answer to that. An answer can also
        // be late, if the app is open in two windows and the other one has asked again since.
        if (_pending.Count == 0 && calendar is not null && (_version is null || version >= _version))
        {
            _calendar = calendar.ToCalendar();
            _version = version;
        }

        return rejected.Count;
    }

    /// <summary>
    /// The clock is what keeps two copies of an app apart. If they just counted, both would use the same numbers after
    /// a phone was set up from the backup of another one.
    /// </summary>
    private long NextNumber() => _lastNumber = Math.Max(_lastNumber + 1, _clock.GetUtcNow().ToUnixTimeMilliseconds());

    internal sealed record State(
        CalendarSnapshot Calendar, bool HasAccount, long? Version, long LastOperation, long LastNumber, IReadOnlyList<Operation> Pending);
}
