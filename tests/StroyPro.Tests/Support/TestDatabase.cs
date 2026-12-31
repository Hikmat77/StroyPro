using Npgsql;

namespace StroyPro.Tests.Support;

/// <summary>
/// Настоящий PostgreSQL в Docker (сервис db-test, порт 5436). Каждый тест получает свою новую базу.
/// </summary>
public static class TestDatabase
{
    private static readonly string Server =
        Environment.GetEnvironmentVariable("STROYPRO_TEST_DB") ?? "Host=127.0.0.1;Port=5436;Username=postgres";

    public static string ConnectionFor(string database) =>
        new NpgsqlConnectionStringBuilder(Server) { Database = database, MaxPoolSize = 20 }.ConnectionString;

    public static async Task<string> CreateAsync(string? template = null)
    {
        var name = $"t_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name}" + (template is null ? "" : $" TEMPLATE {template}"));
        return name;
    }

    public static Task DropAsync(string database) =>
        ExecuteAsync($"DROP DATABASE IF EXISTS {database} WITH (FORCE)");

    private static async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionFor("postgres") + ";Pooling=false");
        try
        {
            await connection.OpenAsync();
        }
        catch (NpgsqlException ex)
        {
            throw new InvalidOperationException(
                "Test PostgreSQL is not running. Start it: docker compose --profile test up -d --wait db-test", ex);
        }
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
