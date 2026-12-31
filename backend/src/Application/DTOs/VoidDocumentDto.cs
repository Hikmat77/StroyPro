using System.ComponentModel.DataAnnotations;
using Application.Common;

namespace Application.DTOs;

/// <summary>Отмена прихода или расхода. Причина обязательна: её увидит ака в журнале.</summary>
public record VoidDocumentDto(
    [Required(ErrorMessage = "Сабаби бекоркуниро нависед"), MaxLength(500, ErrorMessage = Msg.TooLong)] string Reason);
