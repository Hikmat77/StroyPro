using System.Text.Json;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;

namespace StroyPro.Application.DTOs;

public class NotificationFilter : PagedQuery
{
    public bool? IsRead { get; set; }
}

public record NotificationDto(int Id, NotificationKind Kind, string Title, string Body, bool IsRead, DateTime CreatedAt);

public class AuditFilter : DateRangeQuery
{
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public string? Action { get; set; }
    public int? UserId { get; set; }
}

/// <param name="UserName">null — изменение сделала сама система.</param>
public record AuditDto(int Id, string? UserName, string Action, string EntityType, int? EntityId,
    JsonElement? OldValues, JsonElement? NewValues, DateTime CreatedAt);
