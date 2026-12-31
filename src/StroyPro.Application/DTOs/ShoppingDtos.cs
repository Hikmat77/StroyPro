using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;

namespace StroyPro.Application.DTOs;

/// <summary>«Нест»: достаточно текста или товара из каталога.</summary>
public record CreateProductRequestDto(
    [MaxLength(200, ErrorMessage = Msg.TooLong)] string? Text,
    int? ProductId = null,
    string? CustomerPhone = null);

public record UpdateProductRequestStatusDto(ProductRequestStatus Status);

public class ProductRequestFilter : PagedQuery
{
    public ProductRequestStatus? Status { get; set; }
}

public record ProductRequestDto(int Id, string Text, int? ProductId, int AskCount, DateTime LastAskedAt,
    string? CustomerPhone, ProductRequestStatus Status, string CreatedByName, DateTime CreatedAt);

/// <param name="Reasons">Requested — спрашивали, LowStock — кончается, FastSelling — быстро продаётся.</param>
public record ShoppingSuggestionDto(int? ProductId, int? ProductRequestId, string Text, Unit Unit, decimal? InStock,
    decimal SoldPerDay, int AskCount, decimal SuggestedQuantity, IReadOnlyList<string> Reasons);

public record TripItemInputDto(
    int? ProductId,
    int? ProductRequestId,
    [MaxLength(200, ErrorMessage = Msg.TooLong)] string? Text,
    decimal Quantity,
    Unit? Unit = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null);

public record CreateTripDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string Title,
    DateOnly PlannedDate,
    [Required(ErrorMessage = Msg.Required)] IReadOnlyList<TripItemInputDto> Items);

public record UpdateTripDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string Title,
    DateOnly PlannedDate,
    ShoppingTripStatus Status);

public record UpdateTripItemDto(
    bool IsBought,
    decimal? BoughtQuantity = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null);

public class TripFilter : PagedQuery
{
    public ShoppingTripStatus? Status { get; set; }
}

public record TripItemDto(int Id, int? ProductId, int? ProductRequestId, string Text, decimal SuggestedQuantity,
    Unit Unit, bool IsBought, decimal? BoughtQuantity, string? Note);

public record TripDto(int Id, string Title, DateOnly PlannedDate, ShoppingTripStatus Status, string CreatedByName,
    DateTime CreatedAt, IReadOnlyList<TripItemDto> Items);

public record TripListItemDto(int Id, string Title, DateOnly PlannedDate, ShoppingTripStatus Status,
    int ItemsCount, int BoughtCount, DateTime CreatedAt);
