using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

/// <summary>
/// Добавляет запись аудита в тот же DbContext: она сохраняется в одной транзакции с самим изменением.
/// </summary>
public class AuditWriter(AppDbContext db, ICurrentUser currentUser, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public void Add(string action, string entityType, int? entityId, object? oldValues = null, object? newValues = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUser.IdOrNull,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues, Json),
            NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues, Json),
            CreatedAt = time.GetUtcNow().UtcDateTime
        });
}
