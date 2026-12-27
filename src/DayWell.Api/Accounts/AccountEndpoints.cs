using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Email;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace DayWell.Api.Accounts;

public static class AccountEndpoints
{
    private static readonly TimeSpan GuestLifetime = TimeSpan.FromDays(1);

    public static void MapAccounts(this IEndpointRouteBuilder api)
    {
        api.MapGet("/session", GetSession).WithTags("Account").WithSummary("Who is signed in");

        var account = api.MapGroup("/account").WithTags("Account");

        account.MapPost("/register", Register).RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Create an account and sign in").ProducesProblem(StatusCodes.Status409Conflict);
        account.MapPost("/login", Login).RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Sign in").ProducesProblem(StatusCodes.Status401Unauthorized);
        account.MapPost("/demo", StartDemo).RequireRateLimiting(RateLimits.Demo)
            .WithSummary("Sign in as a guest with sample data, deleted after a day");
        account.MapPost("/logout", Logout).WithSummary("Sign out");

        account.MapPost("/confirm-email", ConfirmEmail).RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Confirm the address with the token from the mail").ProducesProblem(StatusCodes.Status400BadRequest);
        account.MapPost("/resend-confirmation", ResendConfirmation).RequireRateLimiting(RateLimits.Credentials).RequireAuthorization()
            .WithSummary("Send the confirmation mail again");
        account.MapPost("/forgot-password", ForgotPassword).RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Send a link for a new password. The answer is the same whether or not the account exists");
        account.MapPost("/reset-password", ResetPassword).RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Set a new password with the token from the mail").ProducesProblem(StatusCodes.Status400BadRequest);

        account.MapDelete("", DeleteAccount).RequireRateLimiting(RateLimits.Credentials).RequireAuthorization()
            .WithSummary("Delete the account and everything in it").ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static async Task<Ok<SessionResponse>> GetSession(
        ClaimsPrincipal principal, AppDbContext db, IOptions<EmailOptions> email, CancellationToken cancellation)
    {
        UserResponse? user = null;

        if (principal.Identity is { IsAuthenticated: true })
        {
            var id = principal.Id();
            user = await db.Users
                .Where(u => u.Id == id)
                .Select(u => new UserResponse(u.Email, u.IsGuest, u.EmailConfirmed, u.Calendar.TimeZoneId))
                .SingleOrDefaultAsync(cancellation);
        }

        return TypedResults.Ok(new SessionResponse(user, email.Value.Provider != EmailProvider.Log));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Register(
        RegisterRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        MailQueue mails,
        MailTexts texts,
        TimeProvider clock,
        CancellationToken cancellation)
    {
        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAt = clock.GetUtcNow(),
            Calendar = NewCalendar(request.TimeZone),
        };

        if (!await TryCreateAsync(users, user, request.Password))
        {
            return Problems.Conflict("email_taken", "There is already an account with this address.");
        }

        await mails.AddAsync(texts.ConfirmEmail(user, await users.GenerateEmailConfirmationTokenAsync(user)), cancellation);
        await signIn.SignInAsync(user, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<bool> TryCreateAsync(UserManager<AppUser> users, AppUser user, string password)
    {
        try
        {
            var result = await users.CreateAsync(user, password);

            return result.Succeeded || result.Errors.All(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName))
                ? result.Succeeded
                : throw new InvalidOperationException($"The account was refused: {result}");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Someone registered the same address between the check and the insert.
            return false;
        }
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Login(
        LoginRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.FindByNameAsync(request.Email);
        var result = user is null
            ? SignInResult.Failed
            : await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            return Problems.Unauthorized("locked_out", "Too many failed attempts. Try again in a few minutes.");
        }

        if (!result.Succeeded)
        {
            return Problems.Unauthorized("wrong_credentials", "The address or the password is wrong.");
        }

        await signIn.SignInAsync(user!, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> StartDemo(
        DemoRequest request,
        AppDbContext db,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        CalendarWriter calendars,
        TimeProvider clock,
        CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        await db.Users.Where(u => u.IsGuest && u.CreatedAt < now - GuestLifetime).ExecuteDeleteAsync(cancellation);

        var guest = new AppUser
        {
            UserName = $"guest-{Guid.NewGuid():N}",
            IsGuest = true,
            CreatedAt = now,
            Calendar = NewCalendar(request.TimeZone),
        };

        var result = await users.CreateAsync(guest);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The guest account was refused: {result}");
        }

        await calendars.ChangeAsync(
            guest.Id,
            calendar =>
            {
                DemoData.AddTo(db, calendar, clock);
                return Task.FromResult(true);
            },
            cancellation);

        await signIn.SignInAsync(guest, isPersistent: true);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> Logout(
        ClaimsPrincipal principal, AppDbContext db, SignInManager<AppUser> signIn, CancellationToken cancellation)
    {
        if (principal.Identity is { IsAuthenticated: true })
        {
            // Nobody can sign in to a guest account again.
            var id = principal.Id();
            await db.Users.Where(u => u.Id == id && u.IsGuest).ExecuteDeleteAsync(cancellation);
        }

        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ConfirmEmail(ConfirmEmailRequest request, UserManager<AppUser> users)
    {
        var user = await users.FindByIdAsync(request.User.ToString());

        return user is not null && (await users.ConfirmEmailAsync(user, request.Token)).Succeeded
            ? TypedResults.NoContent()
            : LinkExpired();
    }

    private static async Task<NoContent> ResendConfirmation(
        ClaimsPrincipal principal, UserManager<AppUser> users, MailQueue mails, MailTexts texts, CancellationToken cancellation)
    {
        if (await users.GetUserAsync(principal) is { IsGuest: false, EmailConfirmed: false } user)
        {
            await mails.AddAsync(texts.ConfirmEmail(user, await users.GenerateEmailConfirmationTokenAsync(user)), cancellation);
        }

        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ForgotPassword(
        ForgotPasswordRequest request, UserManager<AppUser> users, MailQueue mails, MailTexts texts, CancellationToken cancellation)
    {
        if (await users.FindByNameAsync(request.Email) is { } user)
        {
            await mails.AddAsync(texts.ResetPassword(user, await users.GeneratePasswordResetTokenAsync(user)), cancellation);
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResetPassword(ResetPasswordRequest request, UserManager<AppUser> users)
    {
        var user = await users.FindByIdAsync(request.User.ToString());

        return user is not null && (await users.ResetPasswordAsync(user, request.Token, request.Password)).Succeeded
            ? TypedResults.NoContent()
            : LinkExpired();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAccount(
        [FromBody] DeleteAccountRequest request, ClaimsPrincipal principal, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        if (await users.GetUserAsync(principal) is { } user)
        {
            // Counts as a sign-in attempt, so the password cannot be guessed from an unlocked computer either.
            if (!user.IsGuest && !(await signIn.CheckPasswordSignInAsync(user, request.Password ?? "", lockoutOnFailure: true)).Succeeded)
            {
                return Problems.Unauthorized("wrong_credentials", "The password is wrong.");
            }

            await users.DeleteAsync(user);
        }

        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static UserCalendar NewCalendar(string? timeZone) =>
        new() { TimeZoneId = TimeZones.Exists(timeZone) ? timeZone! : TimeZones.Default };

    private static ProblemHttpResult LinkExpired() =>
        Problems.Invalid("link_expired", "This link is no longer valid. Ask for a new one.");
}
