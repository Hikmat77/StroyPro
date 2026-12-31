namespace StroyPro.Infrastructure.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";

    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "StroyPro";
    public string Audience { get; set; } = "StroyPro";
    /// <summary>
    /// Неделя: в магазине не всегда есть интернет для нового входа. Отключённый сотрудник всё равно
    /// теряет доступ сразу (UserSessionValidator).
    /// </summary>
    public int ExpiresHours { get; set; } = 168;

    public void Validate()
    {
        if (System.Text.Encoding.UTF8.GetByteCount(Key) < 32)
            throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 bytes");
    }
}
