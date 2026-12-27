namespace DayWell.Api.Common;

public static class ApiGroup
{
    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (UserGoneException)
            {
                return Problems.Unauthorized("signed_out", "This session is no longer valid.");
            }
        });

        return api;
    }
}
