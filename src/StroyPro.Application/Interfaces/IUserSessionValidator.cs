namespace StroyPro.Application.Interfaces;

/// <summary>
/// Проверяет, что токен ещё действует: сотрудника не отключили, не сменили ему роль или пароль.
/// </summary>
public interface IUserSessionValidator
{
    Task<bool> IsValidAsync(int userId, string? role, string? securityStamp, CancellationToken ct);
    void Forget(int userId);
}
