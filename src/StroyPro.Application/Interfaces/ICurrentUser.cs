using StroyPro.Domain.Enums;

namespace StroyPro.Application.Interfaces;

/// <summary>Кто выполняет запрос. Берётся только из токена, никогда из тела запроса.</summary>
public interface ICurrentUser
{
    /// <summary>null — работает сама система (задача по расписанию, seed).</summary>
    int? IdOrNull { get; }
    string? Role { get; }

    int Id => IdOrNull ?? throw new Common.BusinessException("Аввал ба система ворид шавед", 401);
    bool IsAdmin => Role == Roles.Admin;
    bool IsManagerOrAdmin => Role is Roles.Admin or Roles.Manager;
    /// <summary>Продавец не видит закупочные цены и себестоимость.</summary>
    bool CanSeeCost => IsManagerOrAdmin;
}
