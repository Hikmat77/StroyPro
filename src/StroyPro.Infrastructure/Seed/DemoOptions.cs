namespace StroyPro.Infrastructure.Seed;

/// <summary>Демо-данные: только Development и только по флагу Seed:Demo=true.</summary>
public class DemoOptions
{
    public const string Section = "Seed";

    public bool Demo { get; set; }
    public string? DemoPassword { get; set; }
    public string? AdminPin { get; set; }
    public string? ManagerPin { get; set; }
    public int Days { get; set; } = 60;
}
