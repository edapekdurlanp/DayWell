using System.Text.Json;
using System.Text.Json.Serialization;

namespace DayWell.Api.Common;

/// <summary>How the API reads and writes JSON and reports errors.</summary>
public static class ApiConventions
{
    public static void AddApiConventions(this IHostApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            var json = options.SerializerOptions;
            json.NumberHandling = JsonNumberHandling.Strict;
            json.RespectNullableAnnotations = true;
            json.RespectRequiredConstructorParameters = true;
            json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
            json.Converters.Add(new LocalDateTimeConverter());
            json.Converters.Add(new TimeOfDayConverter());
        });

        // Unreadable JSON is the client's mistake. Answer with 400 in development too, instead of an exception page.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

        builder.Services.AddValidation();
        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions.TryAdd("code", context.ProblemDetails.Status switch
            {
                StatusCodes.Status400BadRequest or StatusCodes.Status415UnsupportedMediaType => "invalid_request",
                StatusCodes.Status401Unauthorized => "signed_out",
                StatusCodes.Status404NotFound => "not_found",
                StatusCodes.Status429TooManyRequests => "too_many_requests",
                _ => "unexpected",
            });

            if (context.ProblemDetails is HttpValidationProblemDetails invalid)
            {
                invalid.Errors = invalid.Errors.ToDictionary(field => NameInJson(field.Key), field => field.Value);
            }
        });
    }

    /// <summary>"Repeat.Until" is called "repeat.until" in a request.</summary>
    private static string NameInJson(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
