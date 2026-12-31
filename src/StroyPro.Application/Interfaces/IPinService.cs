namespace StroyPro.Application.Interfaces;

public interface IPinService
{
    /// <summary>Находит Manager/Admin с таким PIN. Неверный PIN — BusinessException.</summary>
    Task<int> VerifyApproverAsync(string pin, CancellationToken ct);
}
