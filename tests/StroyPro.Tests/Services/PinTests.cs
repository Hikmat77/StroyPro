using Microsoft.EntityFrameworkCore;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class PinTests : ShopTest
{
    private Task<int> Verify(string pin) => Call((IPinService s) => s.VerifyApproverAsync(pin, default));

    private Task SetPin(string pin, string password = TestUsers.Password) =>
        Call((IAuthService s) => s.SetPinAsync(new SetPinDto(password, pin), default));

    [Fact]
    public async Task Pin_identifies_the_approver()
    {
        User.Become(Roles.Seller);
        Assert.Equal(TestUsers.ManagerId, await Verify(TestUsers.ManagerPin));
        Assert.Equal(TestUsers.AdminId, await Verify(TestUsers.AdminPin));
    }

    [Fact]
    public async Task After_five_mistakes_even_the_right_pin_is_blocked()
    {
        User.Become(Roles.Seller);
        for (var i = 0; i < 5; i++)
            await Fails(400, () => Verify("9999"));
        await Fails(400, () => Verify(TestUsers.ManagerPin));

        // Другому сотруднику это не мешает
        User.Become(Roles.Manager);
        Assert.Equal(TestUsers.ManagerId, await Verify(TestUsers.ManagerPin));
    }

    [Fact]
    public async Task Pin_is_stored_as_hash_and_needs_the_password()
    {
        User.Become(Roles.Manager);
        await Fails(400, () => SetPin("4321", password: "wrong"));
        await SetPin("4321");
        Assert.DoesNotContain("4321", await Query(db => db.Users.Where(u => u.Id == TestUsers.ManagerId).Select(u => u.PinHash!).SingleAsync()));
        Assert.Equal(TestUsers.ManagerId, await Verify("4321"));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("1234567")]
    [InlineData("12a4")]
    [InlineData(TestUsers.AdminPin)] // уже занят другим
    public async Task Unsuitable_pin_is_rejected(string pin)
    {
        User.Become(Roles.Manager);
        await Fails(400, () => SetPin(pin));
    }
}
