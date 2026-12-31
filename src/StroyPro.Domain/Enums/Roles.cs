namespace StroyPro.Domain.Enums;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Seller = "Seller";
    public const string AdminOrManager = Admin + "," + Manager;

    public static readonly IReadOnlyList<string> All = [Admin, Manager, Seller];
}
