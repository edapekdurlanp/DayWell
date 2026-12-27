using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tasks;

public static class TaskEndpoints
{
    private const int CompletedTasksShown = 50;

    public static void MapTasks(this IEndpointRouteBuilder api)
    {
        var tasks = api.MapGroup("/tasks").WithTags("Tasks").RequireAuthorization();

        tasks.MapGet("", List).WithSummary("Open tasks and the ones completed last");
        tasks.MapPost("", Create).WithSummary("Add a task and find time for it")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        tasks.MapPut("/{id:guid}", Update).WithSummary("Change a task and plan again")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        tasks.MapDelete("/{id:guid}", Delete).WithSummary("Delete a task and free its time")
            .ProducesProblem(StatusCodes.Status404NotFound);
        tasks.MapPut("/{id:guid}/completion", Complete).WithSummary("Tick a task off and free the time it still had")
            .ProducesProblem(StatusCodes.Status404NotFound);
        tasks.MapDelete("/{id:guid}/completion", Reopen).WithSummary("Open a completed task again")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Ok<List<TaskResponse>>> List(
        ClaimsPrincipal user, AppDbContext db, TimeProvider clock, CancellationToken cancellation)
    {
        var userId = user.Id();
        var calendar = await db.Calendars.FindAsync([userId], cancellation) ?? throw new UserGoneException();
        var completed = db.Tasks
            .Where(task => task.UserId == userId && task.CompletedAt != null)
            .OrderByDescending(task => task.CompletedAt)
            .Take(CompletedTasksShown);

        var tasks = await db.Tasks
            .AsNoTracking()
            .Include(task => task.Blocks)
            .Where(task => task.UserId == userId && (task.CompletedAt == null || completed.Contains(task)))
            .OrderBy(task => task.CompletedAt != null)
            .ThenByDescending(task => task.CompletedAt)
            .ThenBy(task => task.Deadline)
            .ThenByDescending(task => task.Priority)
            .ThenBy(task => task.CreatedAt)
            .ToListAsync(cancellation);

        return TypedResults.Ok(tasks.ConvertAll(task => ToResponse(task, calendar.Now(clock))));
    }

    private static async Task<Results<Created<TaskResponse>, ProblemHttpResult>> Create(
        TaskRequest request, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, TimeProvider clock, CancellationToken cancellation)
    {
        TaskItem? task = null;
        var now = default(DateTime);

        var problem = await calendars.ChangeAsync<ProblemHttpResult?>(
            user.Id(),
            async calendar =>
            {
                now = calendar.Now(clock);

                if (DeadlineProblem(request.Deadline, calendar, clock) is { } problem)
                {
                    return problem;
                }

                if (await HasMaxOpenTasksAsync(db, calendar.UserId, cancellation))
                {
                    return TooManyTasks();
                }

                task = new TaskItem { UserId = calendar.UserId, Title = request.Title, CreatedAt = clock.GetUtcNow() };
                Copy(request, task);
                db.Tasks.Add(task);
                return null;
            },
            cancellation);

        // The task has been planned by now, so the answer already says where it went.
        return task is null ? problem! : TypedResults.Created($"/api/tasks/{task.Id}", ToResponse(task, now));
    }

    private static Task<Results<NoContent, ProblemHttpResult>> Update(
        Guid id,
        TaskRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        TimeProvider clock,
        CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (calendar, task) =>
            {
                // The title of an overdue task can be corrected without inventing a new deadline.
                if (request.Deadline != task.Deadline && DeadlineProblem(request.Deadline, calendar, clock) is { } problem)
                {
                    return Task.FromResult<ProblemHttpResult?>(problem);
                }

                Copy(request, task);
                return Task.FromResult<ProblemHttpResult?>(null);
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Delete(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (_, task) =>
            {
                db.Tasks.Remove(task);
                return Task.FromResult<ProblemHttpResult?>(null);
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Complete(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, TimeProvider clock, CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (calendar, task) =>
            {
                task.Complete(clock.GetUtcNow(), calendar.Now(clock));
                return Task.FromResult<ProblemHttpResult?>(null);
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Reopen(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            async (calendar, task) =>
            {
                if (task.CompletedAt is not null && await HasMaxOpenTasksAsync(db, calendar.UserId, cancellation))
                {
                    return TooManyTasks();
                }

                task.CompletedAt = null;
                return null;
            },
            cancellation);

    /// <param name="change">Returns a problem if the change is not possible.</param>
    private static Task<Results<NoContent, ProblemHttpResult>> ChangeAsync(
        Guid id,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        Func<UserCalendar, TaskItem, Task<ProblemHttpResult?>> change,
        CancellationToken cancellation) =>
        calendars.ChangeAsync<Results<NoContent, ProblemHttpResult>>(
            user.Id(),
            async calendar =>
            {
                var task = await db.Tasks
                    .Include(t => t.Blocks)
                    .SingleOrDefaultAsync(t => t.Id == id && t.UserId == calendar.UserId, cancellation);

                if (task is null)
                {
                    return Problems.NotFound();
                }

                return await change(calendar, task) is { } problem ? problem : TypedResults.NoContent();
            },
            cancellation);

    private static void Copy(TaskRequest request, TaskItem task)
    {
        task.Title = request.Title.Trim();
        task.Minutes = request.Minutes;
        task.Deadline = request.Deadline;
        task.Priority = request.Priority;
    }

    private static ProblemHttpResult? DeadlineProblem(DateOnly deadline, UserCalendar calendar, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(calendar.Now(clock));

        return deadline < today || deadline > today.AddYears(1)
            ? Problems.Invalid("deadline_out_of_range", "The deadline must be between today and a year from now.")
            : null;
    }

    private static async Task<bool> HasMaxOpenTasksAsync(AppDbContext db, Guid userId, CancellationToken cancellation) =>
        await db.Tasks.CountAsync(task => task.UserId == userId && task.CompletedAt == null, cancellation) >= Limits.OpenTasksPerUser;

    private static ProblemHttpResult TooManyTasks() =>
        Problems.LimitReached($"A calendar holds at most {Limits.OpenTasksPerUser} open tasks.");

    private static TaskResponse ToResponse(TaskItem task, DateTime now) => new(
        task.Id,
        task.Title,
        task.Minutes,
        task.Deadline,
        task.Priority,
        task.CompletedAt is not null,
        task.CompletedAt is null ? Math.Max(0, task.Minutes - task.Blocks.Sum(block => block.Range.Minutes)) : 0,
        task.CompletedAt is null ? task.Blocks.Where(block => block.End > now).Min(block => (DateTime?)block.Start) : null);
}
