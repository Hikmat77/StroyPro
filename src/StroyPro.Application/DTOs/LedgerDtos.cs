using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

/// <summary>Оплата долга (клиент платит магазину или магазин платит поставщику).</summary>
/// <param name="ConfirmOverpayment">true — принять сумму больше долга (остаток станет авансом).</param>
public record LedgerPaymentInputDto(
    Guid ClientId,
    int PaymentAccountId,
    decimal Amount,
    bool ConfirmOverpayment = false,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null,
    DateTimeOffset? CreatedAt = null);

/// <summary>Исправление долга, например перенос старого долга из тетради.</summary>
/// <param name="Amount">Плюс — долг растёт, минус — уменьшается.</param>
public record LedgerAdjustmentInputDto(
    Guid ClientId,
    decimal Amount,
    [Required(ErrorMessage = "Сабабро нависед"), MaxLength(500, ErrorMessage = Msg.TooLong)] string Note,
    DateOnly? DueDate = null);

public record LedgerResultDto(int EntryId, decimal Amount, decimal BalanceAfter);

/// <param name="DocumentId">Id продажи или прихода.</param>
/// <param name="BalanceAfter">Долг сразу после этой записи.</param>
public record LedgerEntryDto(int Id, string Type, decimal Amount, decimal BalanceAfter, int? DocumentId,
    string? PaymentAccountName, DateOnly? DueDate, string? Note, string UserName, DateTime CreatedAt);
