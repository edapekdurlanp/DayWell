using System.Text.Json.Nodes;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace DayWell.Api.Common;

/// <summary>The OpenAPI description behind /docs.</summary>
public static class ApiDocument
{
    public static void AddApiDocument(this IHostApplicationBuilder builder) =>
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "DayWell API";
                document.Info.Description =
                    "Times are the user's wall clock (2026-12-29T14:00), without an offset. "
                    + "Errors follow RFC 9457 and carry a stable \"code\". "
                    + "Start with POST /api/account/demo to get a session with sample data.";
                return Task.CompletedTask;
            });

            // The generator cannot see what the converters in LocalTimeJson do.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                var type = context.JsonTypeInfo.Type;
                var example = (Nullable.GetUnderlyingType(type) ?? type) switch
                {
                    var t when t == typeof(DateTime) => "2026-12-29T14:00",
                    var t when t == typeof(TimeOnly) => "09:00",
                    _ => null,
                };

                if (example is not null)
                {
                    schema.Type = Nullable.GetUnderlyingType(type) is null ? JsonSchemaType.String : JsonSchemaType.String | JsonSchemaType.Null;
                    schema.Format = null;
                    schema.Examples = [JsonValue.Create(example)];
                }

                return Task.CompletedTask;
            });
        });

    public static void MapApiDocument(this IEndpointRouteBuilder app)
    {
        app.MapOpenApi();

        // Only the documentation: no toolbar, no chat, no offers, and nothing is reported to anybody.
        app.MapScalarApiReference("/docs", options => options
            .WithTitle("DayWell API")
            .HideDeveloperTools().HideClientButton().DisableAgent().DisableMcp().DisableTelemetry());
    }
}
