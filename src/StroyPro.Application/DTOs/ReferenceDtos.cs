using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

public record CategoryDto(int Id, string Name, int SortOrder, bool IsActive);

public record SaveCategoryDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(100, ErrorMessage = Msg.TooLong)] string Name,
    int SortOrder = 0,
    bool IsActive = true);

public record PaymentAccountDto(int Id, string Name, bool IsCash, int SortOrder, bool IsActive);

public record CreatePaymentAccountDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(50, ErrorMessage = Msg.TooLong)] string Name,
    bool IsCash = false,
    int SortOrder = 0);

/// <summary>IsCash менять нельзя: это изменило бы кассу за прошлые дни.</summary>
public record UpdatePaymentAccountDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(50, ErrorMessage = Msg.TooLong)] string Name,
    int SortOrder = 0,
    bool IsActive = true);
