namespace StroyPro.Infrastructure.Data;

/// <summary>Первый Admin (ака). Данные только из переменных окружения или локальных настроек.</summary>
public class AdminSeedOptions
{
    public const string Section = "AdminSeed";

    public string? Phone { get; set; }
    public string? Password { get; set; }
    public string FullName { get; set; } = "Соҳиби мағоза";
}
