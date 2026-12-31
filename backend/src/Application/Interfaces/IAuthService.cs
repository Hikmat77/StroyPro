using Application.Common;
using Application.DTOs;

namespace Application.Interfaces;

public interface IAuthService
{
    Task<GenericResponse<LoginResultDto>> LoginAsync(LoginDto dto, CancellationToken ct);
    Task<GenericResponse<MeDto>> GetMeAsync(CancellationToken ct);
    Task<GenericResponse<LoginResultDto>> ChangePasswordAsync(ChangePasswordDto dto, CancellationToken ct);
    Task<GenericResponse<bool>> SetPinAsync(SetPinDto dto, CancellationToken ct);
}
