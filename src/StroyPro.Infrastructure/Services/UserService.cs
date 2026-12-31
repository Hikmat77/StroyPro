using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;
using StroyPro.Domain.Enums;
using StroyPro.Domain.Rules;
using StroyPro.Infrastructure.Data;

namespace StroyPro.Infrastructure.Services;

public class UserService(
    AppDbContext db,
    UserManager<AppUser> users,
    IUserSessionValidator sessions,
    AuditWriter audit,
    ICurrentUser currentUser,
    TimeProvider time) : IUserService
{
    public async Task<PagedResponse<UserDto>> GetListAsync(UserFilter filter, CancellationToken ct)
    {
        var query = WithRoles();
        if (filter.IsActive is { } active)
            query = query.Where(x => x.User.IsActive == active);
        if (!string.IsNullOrWhiteSpace(filter.Role))
            query = query.Where(x => x.Role == filter.Role);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.User.FullName.ToLower().Contains(text) || x.User.UserName!.Contains(text));
        }

        var total = await query.CountAsync(ct);
        var page = await query.OrderBy(x => x.User.FullName).ThenBy(x => x.User.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .ToListAsync(ct);
        return PagedResponse<UserDto>.Ok(page.Select(ToDto).ToList(), total, filter);
    }

    public async Task<GenericResponse<UserDto>> GetAsync(int id, CancellationToken ct) =>
        GenericResponse<UserDto>.Ok(await FindDtoAsync(id, ct));

    public async Task<GenericResponse<UserDto>> CreateAsync(CreateUserDto dto, CancellationToken ct)
    {
        CheckRole(dto.Role);
        var phone = PhoneNumber.Normalize(dto.Phone) ?? throw new BusinessException(Msg.BadPhone);
        var user = new AppUser
        {
            UserName = phone,
            PhoneNumber = phone,
            FullName = dto.FullName.Trim(),
            CreatedAt = time.GetUtcNow().UtcDateTime
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, dto.Password));
        IdentityErrors.ThrowIfFailed(await users.AddToRoleAsync(user, dto.Role));
        audit.Add("Create", nameof(AppUser), user.Id, null, new { user.FullName, Phone = phone, dto.Role });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return GenericResponse<UserDto>.Ok(await FindDtoAsync(user.Id, ct), "Корманд илова шуд", 201);
    }

    public async Task<GenericResponse<UserDto>> UpdateAsync(int id, UpdateUserDto dto, CancellationToken ct)
    {
        CheckRole(dto.Role);
        var phone = PhoneNumber.Normalize(dto.Phone) ?? throw new BusinessException(Msg.BadPhone);
        var user = await FindAsync(id);
        var oldRole = (await users.GetRolesAsync(user)).Single();

        // Так в системе всегда остаётся хотя бы один работающий Admin
        if (id == currentUser.Id && (!dto.IsActive || dto.Role != oldRole))
            throw new BusinessException("Шумо нақши худро иваз ё ҳисоби худро хомӯш карда наметавонед");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        audit.Add("Update", nameof(AppUser), id,
            new { user.FullName, Phone = user.UserName, Role = oldRole, user.IsActive },
            new { FullName = dto.FullName.Trim(), Phone = phone, dto.Role, dto.IsActive });

        user.FullName = dto.FullName.Trim();
        user.UserName = user.PhoneNumber = phone;
        user.IsActive = dto.IsActive;
        if (dto.Role == Roles.Seller)
            user.PinHash = null;
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        if (dto.Role != oldRole)
        {
            IdentityErrors.ThrowIfFailed(await users.RemoveFromRoleAsync(user, oldRole));
            IdentityErrors.ThrowIfFailed(await users.AddToRoleAsync(user, dto.Role));
        }
        await transaction.CommitAsync(ct);
        sessions.Forget(id);
        return GenericResponse<UserDto>.Ok(await FindDtoAsync(id, ct), "Сабт шуд");
    }

    public async Task<GenericResponse<bool>> ResetPasswordAsync(int id, ResetPasswordDto dto, CancellationToken ct)
    {
        var user = await FindAsync(id);
        foreach (var validator in users.PasswordValidators)
            IdentityErrors.ThrowIfFailed(await validator.ValidateAsync(users, user, dto.NewPassword));

        user.PasswordHash = users.PasswordHasher.HashPassword(user, dto.NewPassword);
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        audit.Add("ResetPassword", nameof(AppUser), id);
        IdentityErrors.ThrowIfFailed(await users.UpdateSecurityStampAsync(user));
        sessions.Forget(id);
        return GenericResponse<bool>.Ok(true, "Пароли нав сабт шуд");
    }

    private sealed class UserWithRole
    {
        public required AppUser User { get; init; }
        public required string Role { get; init; }
    }

    private IQueryable<UserWithRole> WithRoles() =>
        from user in db.Users.AsNoTracking()
        join userRole in db.UserRoles on user.Id equals userRole.UserId
        join role in db.Roles on userRole.RoleId equals role.Id
        select new UserWithRole { User = user, Role = role.Name! };

    private async Task<UserDto> FindDtoAsync(int id, CancellationToken ct) =>
        ToDto(await WithRoles().FirstOrDefaultAsync(x => x.User.Id == id, ct) ?? throw NotFound());

    private async Task<AppUser> FindAsync(int id) => await users.FindByIdAsync(id.ToString()) ?? throw NotFound();

    private static BusinessException NotFound() => BusinessException.NotFound("Корманд ёфт нашуд");

    private static void CheckRole(string role)
    {
        if (!Roles.All.Contains(role))
            throw new BusinessException("Нақш бояд Admin, Manager ё Seller бошад");
    }

    private static UserDto ToDto(UserWithRole x) => new(x.User.Id, x.User.FullName, x.User.UserName!, x.Role,
        x.User.IsActive, x.User.PinHash is not null, x.User.CreatedAt);
}
