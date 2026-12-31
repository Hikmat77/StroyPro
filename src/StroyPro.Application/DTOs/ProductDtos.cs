using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;

namespace StroyPro.Application.DTOs;

public enum StockFilter { Low, Negative }

public class ProductFilter : PagedQuery
{
    /// <summary>Поиск по коду и имени; слова можно писать в любом порядке.</summary>
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public bool? IsActive { get; set; } = true;
    public bool? IsFavorite { get; set; }
    /// <summary>Low — кончаются, Negative — в минусе.</summary>
    public StockFilter? Stock { get; set; }
}

/// <param name="AverageCost">Средняя закупочная цена; для продавца всегда null.</param>
public record ProductListItemDto(int Id, string Code, string Name, int CategoryId, string CategoryName, Unit Unit,
    decimal SalePrice, decimal MinPrice, decimal? AverageCost, decimal Quantity, decimal MinStock,
    bool IsFavorite, bool IsActive);

public record ProductDto(int Id, string Code, string Name, int CategoryId, string CategoryName, Unit Unit,
    decimal SalePrice, decimal MinPrice, decimal? AverageCost, decimal Quantity, decimal MinStock,
    bool IsFavorite, bool IsActive, DateTime CreatedAt, DateTime UpdatedAt);

/// <param name="Code">Можно не указывать: система сама даст следующий код (C-001).</param>
/// <param name="OpeningQuantity">Остаток, который уже лежит в магазине.</param>
/// <param name="OpeningCost">По какой цене он был куплен.</param>
public record CreateProductDto(
    [MaxLength(30, ErrorMessage = Msg.TooLong)] string? Code,
    [Required(ErrorMessage = Msg.Required), MaxLength(200, ErrorMessage = Msg.TooLong)] string Name,
    int CategoryId,
    Unit Unit,
    decimal SalePrice,
    decimal MinPrice,
    decimal MinStock = 0,
    bool IsFavorite = false,
    decimal OpeningQuantity = 0,
    decimal OpeningCost = 0);

public record UpdateProductDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(30, ErrorMessage = Msg.TooLong)] string Code,
    [Required(ErrorMessage = Msg.Required), MaxLength(200, ErrorMessage = Msg.TooLong)] string Name,
    int CategoryId,
    Unit Unit,
    decimal SalePrice,
    decimal MinPrice,
    decimal MinStock,
    bool IsFavorite,
    bool IsActive);

public record SetFavoriteDto(bool IsFavorite);

public record PriceHistoryDto(int Id, decimal OldSalePrice, decimal NewSalePrice, decimal OldMinPrice,
    decimal NewMinPrice, string ChangedByName, DateTime ChangedAt);

/// <summary>Строка каталога для устройства продавца (без закупочной цены).</summary>
public record CatalogItemDto(int Id, string Code, string Name, string SearchName, int CategoryId, Unit Unit,
    decimal SalePrice, decimal MinPrice, decimal Quantity, decimal MinStock, bool IsFavorite, bool IsActive,
    DateTime UpdatedAt);

/// <param name="ServerTime">Передайте это значение в since при следующем обновлении.</param>
/// <param name="IsFull">true — весь каталог, false — только изменения (в том числе отключённые товары).</param>
public record CatalogDto(DateTime ServerTime, bool IsFull, IReadOnlyList<CatalogItemDto> Items);
