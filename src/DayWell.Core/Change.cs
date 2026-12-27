using System.Buffers.Binary;

namespace DayWell.Core;

/// <summary>One change to a calendar: when it happens and which ids the new items get.</summary>
/// <remarks>
/// The ids follow from the id of the change. If an app and the server make the same change to the same calendar, they end up
/// with the same calendar, so the app can go on working with items that the server has not seen yet.
/// </remarks>
public sealed class Change(Guid id, DateTimeOffset at)
{
    private uint _count;

    /// <summary>In whole milliseconds, which every clock and every database can store.</summary>
    public DateTimeOffset At { get; } = at.AddTicks(-(at.Ticks % TimeSpan.TicksPerMillisecond));

    /// <summary>The first new item gets the id of the change itself, the others the numbers that follow it.</summary>
    public Guid NewId()
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);

        var end = bytes[12..];
        BinaryPrimitives.WriteUInt32BigEndian(end, unchecked(BinaryPrimitives.ReadUInt32BigEndian(end) + _count++));

        return new Guid(bytes, bigEndian: true);
    }
}
