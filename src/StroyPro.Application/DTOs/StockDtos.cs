using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;
using StroyPro.Domain.Enums;

namespace StroyPro.Application.DTOs;

/// <param name="ActualQuantity">Сколько товара реально насчитали. Разницу посчитает сервер.</param>
public record StockAdjustDto(
    int ProductId,
    decimal ActualQuantity,
    [Required(ErrorMessage = Msg.Required), MaxLength(500, ErrorMessage = Msg.TooLong)] string Reason);

public record StockAdjustResultDto(int ProductId, decimal OldQuantity, decimal NewQuantity, decimal Difference);

public class StockMovementFilter : DateRangeQuery
{
    public int? ProductId { get; set; }
    public StockMovementType? Type { get; set; }
}

public record StockMovementDto(int Id, int ProductId, string ProductCode, string ProductName, StockMovementType Type,
    decimal Quantity, decimal UnitCost, StockRefType RefType, int? RefId, string UserName, string? Note, DateTime CreatedAt);

public record StockMismatchDto(int ProductId, string Code, string Name, decimal Quantity, decimal MovementsSum);

/// <summary>Сверка: остаток каждого товара должен равняться сумме его движений.</summary>
public record StockVerifyDto(bool IsOk, int ProductsChecked, IReadOnlyList<StockMismatchDto> Mismatches);
