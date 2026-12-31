using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

public class CustomerFilter : PagedQuery
{
    /// <summary>Имя, село или телефон.</summary>
    public string? Search { get; set; }
    public bool? HasDebt { get; set; }
    public bool? IsActive { get; set; } = true;
}

/// <param name="Balance">Сколько клиент должен магазину (минус — его аванс).</param>
public record CustomerDto(int Id, string FullName, string? Phone, string? Village, string? Note, bool IsActive, decimal Balance);

public record SaveCustomerDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string FullName,
    string? Phone = null,
    [MaxLength(100, ErrorMessage = Msg.TooLong)] string? Village = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null,
    bool IsActive = true);

public class DebtorFilter : PagedQuery
{
    public bool OverdueOnly { get; set; }
}

public record DebtorDto(int Id, string FullName, string? Phone, string? Village, decimal Balance,
    DateTime? LastDebtAt, decimal OverdueAmount, DateOnly? OverdueSince, int DaysOverdue, DateOnly? NextDueDate,
    string? WhatsAppUrl);
