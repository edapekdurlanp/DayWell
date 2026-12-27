using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace DayWell.Api.Devices;

/// <summary>
/// An app in which somebody has signed in. It stays signed in until it signs out, the password is reset
/// or nobody opens it for a long time.
/// </summary>
public sealed class Device
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid UserId { get; init; }

    /// <summary>Only the app knows the token itself.</summary>
    public required byte[] TokenHash { get; init; }

    public required DateTimeOffset LastUsedAt { get; set; }

    /// <summary>Number of the last operation from this app that the calendar here includes.</summary>
    public long LastOperation { get; set; }

    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>A token is long and random, so nobody can guess it from the hash, however fast the hash is.</summary>
    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
