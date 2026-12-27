using System.Web;
using Npgsql;

namespace DayWell.Api.Data;

public static class ConnectionString
{
    /// <summary>
    /// Hosts hand out an address such as postgresql://user:password@host/database?sslmode=require,
    /// while Npgsql expects Host=...;Username=.... Both are accepted.
    /// </summary>
    public static string Normalize(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var address) || address.Scheme is not ("postgres" or "postgresql"))
        {
            return value;
        }

        var user = address.UserInfo.Split(':', 2);
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = address.Host,
            Port = address.Port > 0 ? address.Port : NpgsqlConnection.DefaultPort,
            Database = Uri.UnescapeDataString(address.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(user[0]),
            Password = user.Length > 1 ? Uri.UnescapeDataString(user[1]) : null,
        };

        if (HttpUtility.ParseQueryString(address.Query)["sslmode"] is { } sslMode)
        {
            connection.SslMode = Enum.Parse<SslMode>(sslMode.Replace("-", ""), ignoreCase: true);
        }

        return connection.ConnectionString;
    }
}
