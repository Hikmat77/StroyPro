using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using StroyPro.Application.Common;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public enum AppLock { ProductCreate = 1, ProductRequest = 2, ShopDay = 3, Customer = 4, Supplier = 5, DayClose = 6 }

/// <summary>
/// Одна операция = одна транзакция. Ошибка в любом месте откатывает всё. При конфликте с другой
/// операцией повторяет всё с начала (до 3 раз) на свежих данных.
/// </summary>
public class TransactionRunner(AppDbContext db, VersionedCache cache, ILogger<TransactionRunner> logger)
{
    private const int MaxRetries = 3;

    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            try
            {
                T result;
                await using (var transaction = await db.Database.BeginTransactionAsync(ct))
                {
                    result = await operation();
                    await db.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                }
                // Правило: каталог сбрасывается при любой записи, где участвовал товар
                if (db.ChangeTracker.Entries<Product>().Any())
                    cache.Invalidate(VersionedCache.Catalog);
                return result;
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                if (attempt == MaxRetries)
                    throw BusinessException.Conflict("Ҳамзамон амали дигар иҷро шуд. Боз кӯшиш кунед");
                logger.LogInformation("Concurrent change, retry {Attempt} of {MaxRetries}", attempt + 1, MaxRetries);
                await Task.Delay(Random.Shared.Next(10, 50) * (attempt + 1), ct);
            }
        }
    }

    /// <summary>Замок до конца транзакции. shared — операции не мешают друг другу, но ждут эксклюзивный.</summary>
    public Task LockAsync(AppLock kind, int key, bool shared, CancellationToken ct) => shared
        ? db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock_shared({(int)kind}, {key})", ct)
        : db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(int)kind}, {key})", ct);

    private static bool IsConflict(Exception ex)
    {
        if (ex is DbUpdateConcurrencyException)
            return true;
        var postgres = ex as PostgresException ?? ex.InnerException as PostgresException;
        return postgres?.SqlState switch
        {
            PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => true,
            // Два одинаковых запроса пришли одновременно: повтор найдёт уже созданную запись
            PostgresErrorCodes.UniqueViolation => postgres.ConstraintName?.EndsWith("_client_id") == true,
            _ => false
        };
    }
}
