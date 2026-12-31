using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class AuditService(AppDbContext db) : IAuditService
{
    public async Task<PagedResponse<AuditDto>> GetListAsync(AuditFilter filter, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.EntityType))
            query = query.Where(a => a.EntityType == filter.EntityType);
        if (filter.EntityId is { } entityId)
            query = query.Where(a => a.EntityId == entityId);
        if (!string.IsNullOrWhiteSpace(filter.Action))
            query = query.Where(a => a.Action == filter.Action);
        if (filter.UserId is { } userId)
            query = query.Where(a => a.UserId == userId);
        if (filter.From is { } from)
        {
            var start = ShopClock.DayStartUtc(from);
            query = query.Where(a => a.CreatedAt >= start);
        }
        if (filter.To is { } to)
        {
            var end = ShopClock.DayStartUtc(to.AddDays(1));
            query = query.Where(a => a.CreatedAt < end);
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(a => a.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(a => new { Log = a, UserName = a.User!.FullName }).ToListAsync(ct);
        var items = rows.Select(r => new AuditDto(r.Log.Id, r.UserName, r.Log.Action, r.Log.EntityType, r.Log.EntityId,
            Parse(r.Log.OldValues), Parse(r.Log.NewValues), r.Log.CreatedAt)).ToList();
        return PagedResponse<AuditDto>.Ok(items, total, filter);
    }

    private static JsonElement? Parse(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<JsonElement>(json);
}
