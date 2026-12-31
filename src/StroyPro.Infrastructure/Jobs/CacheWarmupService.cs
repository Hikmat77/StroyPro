using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Interfaces;

namespace StroyPro.Infrastructure.Jobs;

/// <summary>При старте заранее загружает каталог, чтобы первый продавец не ждал.</summary>
public class CacheWarmupService(IServiceScopeFactory scopes, ILogger<CacheWarmupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var catalog = await scope.ServiceProvider.GetRequiredService<IProductService>().GetCatalogAsync(null, stoppingToken);
            await scope.ServiceProvider.GetRequiredService<ICategoryService>().GetListAsync(false, stoppingToken);
            await scope.ServiceProvider.GetRequiredService<IPaymentAccountService>().GetListAsync(false, stoppingToken);
            logger.LogInformation("Catalog cache is warm: {Count} products", catalog.Data!.Items.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Прогрев — только ускорение: без него каталог загрузится при первом запросе
            logger.LogWarning(ex, "Cache warmup failed");
        }
    }
}
