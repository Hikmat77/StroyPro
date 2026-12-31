using Microsoft.EntityFrameworkCore;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class UserServiceTests : ShopTest
{
    private Task<Application.Common.GenericResponse<UserDto>> Create(string phone, string role = Roles.Seller, string password = "seller-123") =>
        Call((IUserService s) => s.CreateAsync(new CreateUserDto("Фаррух", phone, password, role), default));

    [Fact]
    public async Task New_employee_is_created_with_role_and_audited_without_password()
    {
        var user = (await Create("93 555 44 33")).Data!;
        Assert.Equal(("+992935554433", Roles.Seller, true), (user.Phone, user.Role, user.IsActive));

        var audit = await Query(db => db.AuditLogs.SingleAsync(a => a.EntityId == user.Id && a.Action == "Create"));
        Assert.Equal(TestUsers.AdminId, audit.UserId);
        Assert.Contains("Фаррух", audit.NewValues);
        Assert.DoesNotContain("seller-123", audit.NewValues);
    }

    [Fact]
    public async Task Bad_input_is_rejected()
    {
        await Fails(409, () => Create(TestUsers.SellerPhone));
        await Fails(400, () => Create("123"));
        await Fails(400, () => Create("935554433", role: "Owner"));
        await Fails(400, () => Create("935554433", password: "short1"));
        Assert.Equal(3, await Query(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Admin_cannot_lock_himself_out()
    {
        await Fails(400, () => Call((IUserService s) => s.UpdateAsync(TestUsers.AdminId,
            new UpdateUserDto("Ака", TestUsers.AdminPhone, Roles.Admin, IsActive: false), default)));
        await Fails(400, () => Call((IUserService s) => s.UpdateAsync(TestUsers.AdminId,
            new UpdateUserDto("Ака", TestUsers.AdminPhone, Roles.Seller, IsActive: true), default)));
    }

    [Fact]
    public async Task Manager_demoted_to_seller_loses_his_pin()
    {
        await Call((IUserService s) => s.UpdateAsync(TestUsers.ManagerId,
            new UpdateUserDto("М", TestUsers.ManagerPhone, Roles.Seller, IsActive: true), default));
        User.Become(Roles.Seller);
        await Fails(400, () => Call((IPinService s) => s.VerifyApproverAsync(TestUsers.ManagerPin, default)));
    }
}
