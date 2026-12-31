using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace StroyPro.Infrastructure.Services;

/// <summary>
/// Кэш справочников поверх IMemoryCache. Запись увеличивает версию раздела, поэтому чтение, которое началось
/// до записи, не может положить в кэш старые данные под новой версией.
/// </summary>
public class VersionedCache(IMemoryCache cache)
{
    public const string Catalog = "catalog", Categories = "categories", PaymentAccounts = "payment-accounts",
        ExpenseCategories = "expense-categories";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<string, long> _versions = new();

    public async Task<T> GetAsync<T>(string region, Func<Task<T>> load) where T : class
    {
        var key = (region, _versions.GetOrAdd(region, 0));
        if (cache.TryGetValue(key, out T? cached))
            return cached!;
        var data = await load();
        return cache.Set(key, data, Lifetime);
    }

    public void Invalidate(string region) => _versions.AddOrUpdate(region, 1, (_, version) => version + 1);
}
