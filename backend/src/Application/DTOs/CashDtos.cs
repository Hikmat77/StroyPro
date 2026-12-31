using System.ComponentModel.DataAnnotations;
using Application.Common;
using Application.Rules;
using Domain.Enums;

namespace Application.DTOs;

public record ExpenseCategoryDto(int Id, string Name, int SortOrder, bool IsActive);

public record SaveExpenseCategoryDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(100, ErrorMessage = Msg.TooLong)] string Name,
    int SortOrder = 0,
    bool IsActive = true);

public record CreateExpenseDto(
    Guid ClientId,
    int ExpenseCategoryId,
    int PaymentAccountId,
    decimal Amount,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null,
    DateTimeOffset? CreatedAt = null);

public class ExpenseFilter : DateRangeQuery
{
    public int? ExpenseCategoryId { get; set; }
    public DocumentStatus? Status { get; set; }
}

public record ExpenseDto(int Id, int ExpenseCategoryId, string ExpenseCategoryName, string PaymentAccountName,
    decimal Amount, DateOnly ShopDate, string? Note, string UserName, DateTime CreatedAt,
    DocumentStatus Status, string? VoidReason, string? VoidedByName, DateTime? VoidedAt);

/// <param name="Type">Out — ака взял из кассы, In — положил в кассу.</param>
public record CreateCashMovementDto(
    Guid ClientId,
    CashMovementType Type,
    decimal Amount,
    [Required(ErrorMessage = "Сабабро нависед"), MaxLength(500, ErrorMessage = Msg.TooLong)] string Note,
    DateTimeOffset? CreatedAt = null);

public class CashMovementFilter : DateRangeQuery
{
    public CashMovementType? Type { get; set; }
}

public record CashMovementDto(int Id, CashMovementType Type, decimal Amount, DateOnly ShopDate, string Note,
    string UserName, DateTime CreatedAt);

/// <param name="ShopDate">По умолчанию сегодня.</param>
/// <param name="CountedCash">Сколько денег реально насчитали в кассе.</param>
public record CreateDayCloseDto(
    decimal CountedCash,
    DateOnly? ShopDate = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null);

public record CorrectDayCloseDto(
    decimal CountedCash,
    [Required(ErrorMessage = "Сабаби ислоҳро нависед"), MaxLength(500, ErrorMessage = Msg.TooLong)] string Note);

/// <summary>Касса сейчас: из чего складывается ожидаемая сумма.</summary>
public record DayClosePreviewDto(DateOnly ShopDate, decimal OpeningCash, CashFlow Flow, decimal ExpectedCash, bool IsClosed);

/// <param name="LateCash">
/// Наличные операции этого дня, записанные уже после закрытия (например, продажа без интернета пришла позже).
/// </param>
public record DayCloseDto(int Id, DateOnly ShopDate, decimal OpeningCash, decimal ExpectedCash, decimal CountedCash,
    decimal Difference, string? Note, string ClosedByName, DateTime ClosedAt)
{
    public decimal LateCash { get; init; }
}
