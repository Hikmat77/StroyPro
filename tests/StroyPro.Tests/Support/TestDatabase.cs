using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Tests.Support;

/// <summary>
/// Настоящий PostgreSQL в Docker (сервис db-test, порт 5436). Каждый тест получает свою новую базу:
/// она мгновенно копируется из шаблона, где уже выполнены миграции и начальный seed.
/// </summary>
public static class TestDatabase
{
    private static readonly string Server =
        Environment.GetEnvironmentVariable("STROYPRO_TEST_DB") ?? "Host=127.0.0.1;Port=5436;Username=postgres";

    private static readonly Lazy<Task<string>> Template = new(CreateTemplateAsync);

    public static string ConnectionFor(string database) =>
        new NpgsqlConnectionStringBuilder(Server) { Database = database, MaxPoolSize = 20 }.ConnectionString;

    public static async Task<string> CreateAsync()
    {
        var name = $"t_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {await Template.Value}");
        return name;
    }

    public static async Task<string> CreateEmptyAsync()
    {
        var name = $"t_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name}");
        return name;
    }

    public static Task DropAsync(string database) =>
        ExecuteAsync($"DROP DATABASE IF EXISTS {database} WITH (FORCE)");

    private static async Task<string> CreateTemplateAsync()
    {
        var name = await CreateEmptyAsync();
        await using (var provider = ShopTest.BuildServices(name, TimeProvider.System, new TestCurrentUser()))
        {
            await DbInitializer.InitializeAsync(provider);
            await using var scope = provider.CreateAsyncScope();
            await TestUsers.SeedAsync(scope.ServiceProvider);
        }
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DropAsync(name).Wait(TimeSpan.FromSeconds(5));
        return name;
    }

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
