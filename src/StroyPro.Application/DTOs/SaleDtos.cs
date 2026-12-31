using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;

namespace StroyPro.Application.DTOs;

/// <param name="UnitPrice">Цена после торга.</param>
public record SaleItemInputDto(int ProductId, decimal Quantity, decimal UnitPrice);

public record SaleDebtInputDto(decimal Amount, DateOnly? DueDate = null);

/// <param name="ClientId">Guid от устройства: повтор с тем же ClientId вернёт ту же продажу.</param>
/// <param name="ApproverPin">PIN мудира, если итог ниже минимальной цены.</param>
/// <param name="CreatedAt">Время продажи на устройстве (для продаж без интернета).</param>
public record CreateSaleDto(
    Guid ClientId,
    [Required(ErrorMessage = Msg.Required)] IReadOnlyList<SaleItemInputDto> Items,
    IReadOnlyList<PaymentInputDto>? Payments = null,
    decimal Discount = 0,
    int? CustomerId = null,
    SaleDebtInputDto? Debt = null,
    string? ApproverPin = null,
    DateTimeOffset? CreatedAt = null);

public record VoidSaleDto(
    [Required(ErrorMessage = "Сабаби бекоркуниро нависед"), MaxLength(500, ErrorMessage = Msg.TooLong)] string Reason);

/// <param name="CostPrice">Себестоимость на момент продажи; для продавца null.</param>
public record SaleItemDto(int ProductId, string ProductName, Unit Unit, decimal Quantity,
    decimal ListPrice, decimal UnitPrice, decimal? CostPrice, decimal LineTotal);

public record SaleDto(int Id, Guid ClientId, int Number, DateOnly ShopDate, int? CustomerId, string? CustomerName,
    int SellerId, string SellerName, decimal Subtotal, decimal Discount, decimal Total, decimal PaidTotal,
    decimal DebtAmount, SaleStatus Status, string? ApprovedByName, string? VoidReason, string? VoidedByName,
    DateTime? VoidedAt, DateTime CreatedAt, DateTime SyncedAt,
    IReadOnlyList<SaleItemDto> Items, IReadOnlyList<PaymentDto> Payments)
{
    /// <summary>Предупреждения, которые не мешают продаже (например, остаток ушёл в минус).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public record SaleListItemDto(int Id, int Number, DateOnly ShopDate, string? CustomerName, string SellerName,
    decimal Total, decimal PaidTotal, decimal DebtAmount, SaleStatus Status, int ItemsCount, DateTime CreatedAt);

public class SaleFilter : DateRangeQuery
{
    public int? SellerId { get; set; }
    public int? CustomerId { get; set; }
    public SaleStatus? Status { get; set; }
    public bool? HasDebt { get; set; }
    public int? Number { get; set; }
}

/// <summary>Смена продавца: сколько продал и сколько денег принял.</summary>
public record MyShiftDto(DateOnly ShopDate, int SalesCount, decimal Total, decimal DebtTotal,
    IReadOnlyList<PaymentDto> Payments, IReadOnlyList<SaleListItemDto> Sales);
