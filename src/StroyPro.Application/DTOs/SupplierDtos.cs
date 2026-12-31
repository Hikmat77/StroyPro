using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

public class SupplierFilter : PagedQuery
{
    public string? Search { get; set; }
    public bool? HasDebt { get; set; }
    public bool? IsActive { get; set; } = true;
}

/// <param name="Balance">Сколько магазин должен поставщику.</param>
public record SupplierDto(int Id, string Name, string? Phone, string? Market, string? Note, bool IsActive, decimal Balance);

public record SaveSupplierDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string Name,
    string? Phone = null,
    [MaxLength(100, ErrorMessage = Msg.TooLong)] string? Market = null,
    [MaxLength(500, ErrorMessage = Msg.TooLong)] string? Note = null,
    bool IsActive = true);
