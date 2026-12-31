using Microsoft.Extensions.Configuration;
using Npgsql;

namespace StroyPro.Infrastructure.Data;

public static class ConnectionStrings
{
    /// <summary>
    /// Railway даёт DATABASE_URL вида postgresql://user:pass@host:port/db; локально используется
    /// ConnectionStrings:DefaultConnection.
    /// </summary>
    public static string Resolve(IConfiguration configuration)
    {
        var url = configuration["DATABASE_URL"];
        if (!string.IsNullOrWhiteSpace(url))
            return FromUrl(url);

        return configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database is not configured: set ConnectionStrings:DefaultConnection or DATABASE_URL");
    }

    public static string FromUrl(string url)
    {
        var uri = new Uri(url);
        var credentials = uri.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null
        }.ConnectionString;
    }
}
