using StroyPro.Application.Common;
using StroyPro.Application.DTOs;

namespace StroyPro.Application.Interfaces;

public interface IAuthService
{
    Task<GenericResponse<LoginResultDto>> LoginAsync(LoginDto dto, CancellationToken ct);
    Task<GenericResponse<MeDto>> GetMeAsync(CancellationToken ct);
    Task<GenericResponse<LoginResultDto>> ChangePasswordAsync(ChangePasswordDto dto, CancellationToken ct);
    Task<GenericResponse<bool>> SetPinAsync(SetPinDto dto, CancellationToken ct);
}
