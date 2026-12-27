using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core;
using DayWell.Core.Tasks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tasks;

public static class TaskEndpoints
{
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

    private static async Task<Ok<IReadOnlyList<TaskResponse>>> List(
        ClaimsPrincipal user, AppDbContext db, TimeProvider clock, CancellationToken cancellation)
    {
        var calendar = await db.Calendars.FindAsync([user.Id()], cancellation) ?? throw new UserGoneException();
        var tasks = db.Tasks.AsNoTracking().Of(user.Id());
        var completedLast = tasks
            .Where(task => task.CompletedAt != null)
            .OrderByDescending(task => task.CompletedAt).ThenBy(task => task.Id)
            .Take(TaskResponse.CompletedShown);

        var shown = await tasks
            .Include(task => task.Blocks)
            .Where(task => task.CompletedAt == null || completedLast.Contains(task))
            .ToListAsync(cancellation);

        return TypedResults.Ok(TaskResponse.List(shown, calendar.LocalTime(clock.GetUtcNow())));
    }

    private static async Task<Results<Created<TaskResponse>, ProblemHttpResult>> Create(
        TaskRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation)
    {
        var (added, problem) = await calendars.ChangeAsync(
            user.Id(), (calendar, change) => calendar.AddTask(request, change), cancellation);

        return added is null ? problem!.ToResult() : TypedResults.Created($"/api/tasks/{added.Id}", added);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(
        Guid id, TaskRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ChangeTask(id, request, change), cancellation, task: id))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.RemoveTask(id, change), cancellation, task: id))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Complete(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.CompleteTask(id, change), cancellation, task: id))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Reopen(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ReopenTask(id, change), cancellation, task: id))
        .OrNoContent();
}
