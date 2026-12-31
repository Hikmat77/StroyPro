namespace StroyPro.Domain.Entities;

public class AuditLog : IAppendOnly
{
    public int Id { get; set; }
    /// <summary>null — изменение сделала сама система (seed, задача по расписанию).</summary>
    public int? UserId { get; set; }
    public AppUser? User { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public int? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public DateTime CreatedAt { get; set; }
}
