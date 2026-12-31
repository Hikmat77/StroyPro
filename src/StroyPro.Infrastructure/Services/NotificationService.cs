using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class NotificationService(AppDbContext db, IMapper mapper, ICurrentUser currentUser) : INotificationService
{
    public async Task<PagedResponse<NotificationDto>> GetListAsync(NotificationFilter filter, CancellationToken ct)
    {
        var query = db.Notifications.AsNoTracking().Where(n => n.ForRole == currentUser.Role);
        if (filter.IsRead is { } isRead)
            query = query.Where(n => n.IsRead == isRead);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ProjectTo<NotificationDto>(mapper.ConfigurationProvider)
            .ToListAsync(ct);
        return PagedResponse<NotificationDto>.Ok(items, total, filter);
    }

    public async Task<GenericResponse<bool>> MarkReadAsync(int? id, CancellationToken ct)
    {
        var changed = await db.Notifications
            .Where(n => n.ForRole == currentUser.Role && (id == null || n.Id == id))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        if (id is not null && changed == 0)
            throw BusinessException.NotFound("Огоҳинома ёфт нашуд");
        return GenericResponse<bool>.Ok(true);
    }
}
