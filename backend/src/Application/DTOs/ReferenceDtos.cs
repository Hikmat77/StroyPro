using System.ComponentModel.DataAnnotations;
using Application.Common;

namespace Application.DTOs;

public record CategoryDto(int Id, string Name, int SortOrder, bool IsActive);

public record SaveCategoryDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(100, ErrorMessage = Msg.TooLong)] string Name,
    int SortOrder = 0,
    bool IsActive = true);

/// <param name="OutgoingOnly">true — только для прихода, поставщиков и расходов («Пули ака»); покупателю не показывать.</param>
public record PaymentAccountDto(int Id, string Name, bool IsCash, bool OutgoingOnly, int SortOrder, bool IsActive);

public record CreatePaymentAccountDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(50, ErrorMessage = Msg.TooLong)] string Name,
    bool IsCash = false,
    int SortOrder = 0);

/// <summary>IsCash менять нельзя: это изменило бы кассу за прошлые дни.</summary>
public record UpdatePaymentAccountDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(50, ErrorMessage = Msg.TooLong)] string Name,
    int SortOrder = 0,
    bool IsActive = true);
