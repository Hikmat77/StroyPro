using Application.Common;
using Application.DTOs;

namespace Application.Interfaces;

public interface IUserService
{
    Task<PagedResponse<UserDto>> GetListAsync(UserFilter filter, CancellationToken ct);
    Task<GenericResponse<UserDto>> GetAsync(int id, CancellationToken ct);
    Task<GenericResponse<UserDto>> CreateAsync(CreateUserDto dto, CancellationToken ct);
    Task<GenericResponse<UserDto>> UpdateAsync(int id, UpdateUserDto dto, CancellationToken ct);
    Task<GenericResponse<bool>> ResetPasswordAsync(int id, ResetPasswordDto dto, CancellationToken ct);
}
