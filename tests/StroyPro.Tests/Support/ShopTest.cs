using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StroyPro.Application.Common;
using StroyPro.Application.Interfaces;
using StroyPro.Infrastructure;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Tests.Support;

/// <summary>
/// База для тестов сервисов: настоящие сервисы, настоящий PostgreSQL, свои часы и свой «вошедший» сотрудник.
/// </summary>
public abstract partial class ShopTest : IAsyncLifetime
{
    private string _database = "";
    private ServiceProvider _services = null!;

    protected TestTimeProvider Clock { get; } = new();
    protected TestCurrentUser User { get; } = new();

    public virtual async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _services = BuildServices(_database, Clock, User);
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await TestDatabase.DropAsync(_database);
    }

    internal static ServiceProvider BuildServices(string database, TimeProvider clock, ICurrentUser user)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = TestDatabase.ConnectionFor(database),
            ["Jwt:Key"] = new string('k', 40)
        }).Build();
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration);
        services.AddInfrastructure(configuration);
        services.Replace(ServiceDescriptor.Singleton(clock));
        services.AddSingleton(user);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>Один вызов сервиса = один scope, как один HTTP-запрос.</summary>
    protected async Task<T> Call<TService, T>(Func<TService, Task<T>> action) where TService : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    protected async Task<T> InScope<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    protected async Task<T> Query<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = _services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected Task<int> Sql(string sql) => Query(db => db.Database.ExecuteSqlRawAsync(sql));

    protected static async Task<BusinessException> Fails(int statusCode, Func<Task> action)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(action);
        Assert.True(statusCode == error.StatusCode, $"Expected {statusCode}, got {error.StatusCode}: {error.Message}");
        return error;
    }
}

public static class ServiceProviderExtensions
{
    public static T Get<T>(this IServiceProvider services) where T : notnull => services.GetRequiredService<T>();
}
