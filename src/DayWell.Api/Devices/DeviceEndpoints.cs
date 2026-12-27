using System.Security.Claims;
using DayWell.Api.Accounts;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core;
using DayWell.Core.Devices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Devices;

/// <param name="Token">Identifies the app from now on: "Authorization: Bearer ...". It is shown only this once.</param>
public sealed record DeviceResponse(string Token);

public static class DeviceEndpoints
{
    /// <summary>Enough for some years in a calendar that was filled without an account.</summary>
    private const int MaxSyncBytes = 4 * 1024 * 1024;

    public static void MapDevices(this IEndpointRouteBuilder api)
    {
        api.MapPost("/devices", SignIn).WithTags("Apps").RequireRateLimiting(RateLimits.Credentials)
            .WithSummary("Sign in with an app").ProducesValidationProblem().ProducesProblem(StatusCodes.Status401Unauthorized);

        api.MapPost("/sync", Sync).WithTags("Apps").RequireRateLimiting(RateLimits.Sync)
            .RequireAuthorization(policy => policy.RequireClaim(DeviceAuthentication.DeviceClaim))
            .WithMetadata(new RequestSizeLimitAttribute(MaxSyncBytes))
            // Every operation is checked on its own. The general way cannot look into a body whose type depends on the path.
            .DisableValidation()
            .WithSummary("Repeat what was done in an app without a connection, and get the calendar")
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<Ok<DeviceResponse>, ProblemHttpResult>> SignIn(
        LoginRequest request, PasswordCheck passwords, AppDbContext db, TimeProvider clock, CancellationToken cancellation)
    {
        var (user, problem) = await passwords.CheckAsync(request.Email, request.Password);

        if (user is null)
        {
            return problem!.ToResult();
        }

        var token = Device.NewToken();
        db.Devices.Add(new Device { UserId = user.Id, TokenHash = Device.Hash(token), LastUsedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(cancellation);

        return TypedResults.Ok(new DeviceResponse(token));
    }

    private static async Task<Results<Ok<SyncResponse>, ProblemHttpResult>> Sync(
        SyncRequest request, ClaimsPrincipal principal, AppDbContext db, CalendarWriter calendars, TimeProvider clock, CancellationToken cancellation)
    {
        if (request.Operations.Count > SyncRequest.MaxOperations)
        {
            return Problems.Invalid("too_many_operations", $"Send at most {SyncRequest.MaxOperations} operations at once.");
        }

        var userId = principal.Id();
        var deviceId = Guid.Parse(principal.FindFirstValue(DeviceAuthentication.DeviceClaim)!);
        var device = await db.Devices.SingleAsync(d => d.Id == deviceId, cancellation);

        // By far the most frequent case: nothing has happened, neither here nor there.
        if (request.Operations.Count == 0
            && !IsFromCopy(request, device)
            && await db.Calendars.AnyAsync(c => c.UserId == userId && c.Version == request.Version, cancellation))
        {
            return TypedResults.Ok(new SyncResponse(request.Version!.Value, device.LastOperation, null, []));
        }

        try
        {
            var response = await calendars.LockAsync(
                userId,
                async calendar =>
                {
                    // The app may have sent the same operations twice at the same time.
                    await db.Entry(device).ReloadAsync(cancellation);

                    if (IsFromCopy(request, device))
                    {
                        return null;
                    }

                    await db.Tasks.Of(userId).Include(task => task.Blocks).LoadAsync(cancellation);
                    var rejected = Repeat(request.Operations, calendar, device, clock.GetUtcNow());

                    return new SyncResponse(calendar.Version, device.LastOperation, CalendarSnapshot.Of(calendar), rejected);
                },
                cancellation);

            return response is null
                ? Problems.Unauthorized("signed_out", "This app is a copy of another one and has to sign in for itself.")
                : TypedResults.Ok(response);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate())
        {
            return Problems.Conflict("id_taken", "An id in this request belongs to something else already.");
        }
    }

    /// <summary>
    /// A phone that was set up from the backup of another one has its token too. Then each of them would take what the other
    /// has sent for something of its own that has arrived already, so the first one that notices has to get a new token.
    /// </summary>
    private static bool IsFromCopy(SyncRequest request, Device device) =>
        device.LastOperation != 0
        && device.LastOperation != request.LastOperation
        // The app only does not know the number yet if the last answer has got lost, and then it sends the same again.
        && request.Operations.All(operation => operation.Number != device.LastOperation);

    /// <summary>Does here what was done in the app. Returns what is not possible any more.</summary>
    private static List<long> Repeat(IEnumerable<Operation> operations, UserCalendar calendar, Device device, DateTimeOffset now)
    {
        var rejected = new List<long>();

        foreach (var operation in operations.Where(operation => operation.Number > device.LastOperation).OrderBy(operation => operation.Number))
        {
            // The clock of a phone may be ahead.
            var change = calendar.NewChange(operation.Id, operation.At < now ? operation.At.ToUniversalTime() : now);
            var reply = CalendarApi.Handle(calendar, new Request(operation.Method, operation.Path, operation.Body), change);

            if (operation.Status < 400 && !reply.IsSuccess)
            {
                rejected.Add(operation.Number);
            }

            device.LastOperation = operation.Number;
        }

        return rejected;
    }
}
