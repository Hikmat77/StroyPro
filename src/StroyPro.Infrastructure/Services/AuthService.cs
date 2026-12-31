using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Auth;

namespace StroyPro.Infrastructure.Services;

public class AuthService(
    UserManager<AppUser> users,
    TokenService tokens,
    PinService pins,
    IUserSessionValidator sessions,
    AuditWriter audit,
    ICurrentUser currentUser,
    ILogger<AuthService> logger) : IAuthService
{
    private const string WrongLogin = "Рақами телефон ё парол нодуруст аст";

    public async Task<GenericResponse<LoginResultDto>> LoginAsync(LoginDto dto, CancellationToken ct)
    {
        var phone = PhoneNumber.Normalize(dto.Phone);
        var user = phone is null ? null : await users.FindByNameAsync(phone);
        if (user is null)
            throw new BusinessException(WrongLogin, 401);

        if (await users.IsLockedOutAsync(user))
            throw new BusinessException("Кӯшишҳо аз ҳад зиёд шуд. Баъд аз 5 дақиқа боз кӯшиш кунед", 401);

        if (!await users.CheckPasswordAsync(user, dto.Password))
        {
            await users.AccessFailedAsync(user);
            logger.LogWarning("Failed login for user {UserId}", user.Id);
            throw new BusinessException(WrongLogin, 401);
        }

        if (!user.IsActive)
            throw new BusinessException("Ҳисоби шумо хомӯш карда шудааст. Ба соҳиби мағоза муроҷиат кунед", 401);

        await users.ResetAccessFailedCountAsync(user);
        logger.LogInformation("User {UserId} logged in", user.Id);
        return GenericResponse<LoginResultDto>.Ok(await CreateSessionAsync(user));
    }

    public async Task<GenericResponse<MeDto>> GetMeAsync(CancellationToken ct)
    {
        var user = await GetCurrentAsync();
        return GenericResponse<MeDto>.Ok(ToMe(user, await RoleOfAsync(user)));
    }

    public async Task<GenericResponse<LoginResultDto>> ChangePasswordAsync(ChangePasswordDto dto, CancellationToken ct)
    {
        var user = await GetCurrentAsync();
        audit.Add("ChangePassword", nameof(AppUser), user.Id);
        var result = await users.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        IdentityErrors.ThrowIfFailed(result);
        sessions.Forget(user.Id);

        // Старые токены больше не действуют, поэтому сразу отдаём новый
        return GenericResponse<LoginResultDto>.Ok(await CreateSessionAsync(user), "Парол иваз шуд");
    }

    public async Task<GenericResponse<bool>> SetPinAsync(SetPinDto dto, CancellationToken ct)
    {
        if (!PinService.IsValidFormat(dto.Pin))
            throw new BusinessException("PIN бояд аз 4 то 6 рақам бошад");

        var user = await GetCurrentAsync();
        if (await RoleOfAsync(user) == Roles.Seller)
            throw BusinessException.Forbidden("PIN танҳо барои мудир ва соҳиб лозим аст");
        if (!await users.CheckPasswordAsync(user, dto.Password))
            throw new BusinessException("Парол нодуруст аст");

        // Одинаковый PIN у двоих сделал бы неясным, кто разрешил скидку
        if (await pins.FindOwnerAsync(dto.Pin, ct) is { } owner && owner.Id != user.Id)
            throw new BusinessException("Ин PIN мувофиқ нест, дигарашро интихоб кунед");

        user.PinHash = users.PasswordHasher.HashPassword(user, dto.Pin);
        audit.Add("SetPin", nameof(AppUser), user.Id);
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        return GenericResponse<bool>.Ok(true, "PIN сабт шуд");
    }

    private async Task<AppUser> GetCurrentAsync() =>
        await users.FindByIdAsync(currentUser.Id.ToString()) ?? throw new BusinessException(WrongLogin, 401);

    private async Task<string> RoleOfAsync(AppUser user) => (await users.GetRolesAsync(user)).Single();

    private async Task<LoginResultDto> CreateSessionAsync(AppUser user)
    {
        var role = await RoleOfAsync(user);
        var (token, expiresAt) = tokens.Create(user, role);
        return new LoginResultDto(token, expiresAt, ToMe(user, role));
    }

    private static MeDto ToMe(AppUser user, string role) =>
        new(user.Id, user.FullName, user.UserName!, role, user.PinHash is not null);
}
