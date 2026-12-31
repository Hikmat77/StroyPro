using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

public record LoginDto(
    [Required(ErrorMessage = Msg.Required)] string Phone,
    [Required(ErrorMessage = Msg.Required)] string Password);

public record MeDto(int Id, string FullName, string Phone, string Role, bool HasPin);

public record LoginResultDto(string Token, DateTime ExpiresAt, MeDto User);

public record ChangePasswordDto(
    [Required(ErrorMessage = Msg.Required)] string CurrentPassword,
    [Required(ErrorMessage = Msg.Required)] string NewPassword);

/// <param name="Password">Пароль подтверждает, что PIN ставит сам хозяин телефона.</param>
public record SetPinDto(
    [Required(ErrorMessage = Msg.Required)] string Password,
    [Required(ErrorMessage = Msg.Required)] string Pin);
