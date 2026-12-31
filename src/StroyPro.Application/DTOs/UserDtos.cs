using System.ComponentModel.DataAnnotations;
using StroyPro.Application.Common;

namespace StroyPro.Application.DTOs;

public class UserFilter : PagedQuery
{
    public string? Search { get; set; }
    public string? Role { get; set; }
    public bool? IsActive { get; set; }
}

public record UserDto(int Id, string FullName, string Phone, string Role, bool IsActive, bool HasPin, DateTime CreatedAt);

public record CreateUserDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string FullName,
    [Required(ErrorMessage = Msg.Required)] string Phone,
    [Required(ErrorMessage = Msg.Required)] string Password,
    [Required(ErrorMessage = Msg.Required)] string Role);

public record UpdateUserDto(
    [Required(ErrorMessage = Msg.Required), MaxLength(150, ErrorMessage = Msg.TooLong)] string FullName,
    [Required(ErrorMessage = Msg.Required)] string Phone,
    [Required(ErrorMessage = Msg.Required)] string Role,
    bool IsActive);

public record ResetPasswordDto([Required(ErrorMessage = Msg.Required)] string NewPassword);
