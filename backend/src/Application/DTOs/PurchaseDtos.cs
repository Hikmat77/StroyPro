using System.ComponentModel.DataAnnotations;
using Application.Common;
using Domain.Enums;

namespace Application.DTOs;

public record NewProductDto(
    [MaxLength(30, ErrorMessage = Msg.TooLong)] string? Code,
    [Required(ErrorMessage = Msg.Required), MaxLength(200, ErrorMessage = Msg.TooLong)] string Name,
    int CategoryId,
    Unit Unit,
    decimal SalePrice,
    decimal MinPrice,
    decimal MinStock = 0,
    bool IsFavorite = false);

/// <summary>Либо ProductId (товар есть в каталоге), либо NewProduct (создать прямо сейчас).</summary>
/// <param name="TripItemId">Строка списка для базара, которую закрывает этот товар (нужно для новых товаров).</param>
public record PurchaseItemInputDto(int? ProductId, NewProductDto? NewProduct, decimal Quantity, decimal UnitCost,
    int? TripItemId = null);

/// <param name="ClientId">Guid от устройства: повтор не создаст второй приход.</param>
/// <param name="ShoppingTripId">Список для базара: купленные строки отметятся сами.</param>
/// <param name="Payments">Что оплатили сразу. Остаток записывается в долг поставщику.</param>
public record CreatePurchaseDto(
    Guid ClientId,
    int? SupplierId,
    [Required(ErrorMessage = Msg.Required)] IReadOnlyList<PurchaseItemInputDto> Items,
    IReadOnlyList<PaymentInputDto>? Payments = null,
    DateOnly? DebtDueDate = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null,
    DateTimeOffset? CreatedAt = null,
    int? ShoppingTripId = null);

public record PurchaseItemDto(int ProductId, string ProductCode, string ProductName, Unit Unit,
    decimal Quantity, decimal UnitCost, decimal LineTotal);

public record PurchaseDto(int Id, Guid ClientId, DateOnly ShopDate, int? SupplierId, string? SupplierName,
    decimal Total, decimal PaidTotal, decimal DebtAmount, int? ShoppingTripId, string? Note, string UserName, DateTime CreatedAt,
    DocumentStatus Status, string? VoidReason, string? VoidedByName, DateTime? VoidedAt,
    IReadOnlyList<PurchaseItemDto> Items, IReadOnlyList<PaymentDto> Payments)
{
    /// <summary>На что обратить внимание после отмены: остаток ушёл в минус, таъминкунанда должен нам.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public record PurchaseListItemDto(int Id, DateOnly ShopDate, int? SupplierId, string? SupplierName,
    decimal Total, decimal PaidTotal, decimal DebtAmount, int ItemsCount, string UserName, DateTime CreatedAt, DocumentStatus Status);

public class PurchaseFilter : DateRangeQuery
{
    public int? SupplierId { get; set; }
    public DocumentStatus? Status { get; set; }
}
