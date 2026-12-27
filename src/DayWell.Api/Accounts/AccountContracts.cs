using System.ComponentModel.DataAnnotations;

namespace DayWell.Api.Accounts;

public sealed record RegisterRequest(
    [Required, RegularExpression(RegisterRequest.OneAddress), StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    string? TimeZone = null)
{
    /// <summary>
    /// Only the simple form, name@domain. [EmailAddress] also accepts "ada@example.com,x", which some mail services
    /// read as a list of two addresses.
    /// </summary>
    private const string OneAddress = """[^\s@,;:<>()\[\]"\\]+@[^\s@,;:<>()\[\]"\\]+""";
}

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public sealed record DemoRequest(string? TimeZone = null);

public sealed record ConfirmEmailRequest(Guid User, [Required] string Token);

public sealed record ForgotPasswordRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    Guid User,
    [Required] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

/// <param name="Password">Not needed for guests, who have none.</param>
public sealed record DeleteAccountRequest(string? Password = null);

/// <param name="User">Null when nobody is signed in.</param>
/// <param name="SendsEmail">False on a server without a mail provider, where reminders cannot arrive.</param>
public sealed record SessionResponse(UserResponse? User, bool SendsEmail);

public sealed record UserResponse(string? Email, bool IsGuest, bool IsEmailConfirmed, string TimeZone);
