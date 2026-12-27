using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using DayWell.Core.Common;

namespace DayWell.Core.Devices;

/// <summary>Checks a request against its attributes, as ASP.NET Core does for the REST API. The apps come without ASP.NET Core.</summary>
internal static class RequestValidation
{
    /// <summary>What is wrong, by the name of the value in the request. Null if everything is fine.</summary>
    public static Dictionary<string, string[]>? Check(object request)
    {
        var errors = new List<(string Name, string Message)>();
        Check(request, "", errors);

        return errors.Count == 0
            ? null
            : errors.GroupBy(error => error.Name, error => error.Message).ToDictionary(group => group.Key, group => group.ToArray());
    }

    private static void Check(object item, string path, List<(string Name, string Message)> errors)
    {
        var errorsBefore = errors.Count;

        // Requests are records, and the attributes of a record stand at the parameters of its constructor.
        foreach (var parameter in item.GetType().GetConstructors().MaxBy(constructor => constructor.GetParameters().Length)!.GetParameters())
        {
            var name = parameter.Name!;
            var value = item.GetType().GetProperty(name)!.GetValue(item);
            var context = new ValidationContext(item, name, serviceProvider: null, items: null) { MemberName = name };

            foreach (var attribute in parameter.GetCustomAttributes<ValidationAttribute>())
            {
                if (attribute.GetValidationResult(value, context) is { } failure)
                {
                    errors.Add((JsonFormats.NameInJson(path + name), failure.ErrorMessage ?? ""));
                }
            }

            foreach (var (part, position) in PartsOf(value))
            {
                if (part is null)
                {
                    errors.Add((JsonFormats.NameInJson(path + name + position), "This value is missing."));
                }
                else
                {
                    Check(part, $"{path}{name}{position}.", errors);
                }
            }
        }

        // Rules about several values only make sense if each of them is fine.
        if (errors.Count == errorsBefore && item is IValidatableObject rules)
        {
            errors.AddRange(
                from failure in rules.Validate(new ValidationContext(item, item.GetType().Name, serviceProvider: null, items: null))
                from member in failure.MemberNames
                select (JsonFormats.NameInJson(path + member), failure.ErrorMessage ?? ""));
        }
    }

    /// <summary>The records inside a value: itself, or the items of a list with their positions.</summary>
    private static IEnumerable<(object? Part, string Position)> PartsOf(object? value) => value switch
    {
        IEnumerable list when HoldsRecords(list) => list.Cast<object?>().Select((item, index) => (item, $"[{index}]")),
        not null when IsRecord(value.GetType()) => [(value, "")],
        _ => [],
    };

    private static bool HoldsRecords(IEnumerable list) =>
        list.GetType().GetInterfaces().Any(type => type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            && IsRecord(type.GenericTypeArguments[0]));

    private static bool IsRecord(Type type) => type.IsClass && type.Assembly == typeof(RequestValidation).Assembly;
}
