using System.Net;
using System.Net.Http.Json;
using StroyPro.Application.DTOs;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Api;

public class AuthApiTests : IAsyncLifetime
{
    private readonly ApiFixture _api = new();

    public Task InitializeAsync() => _api.InitializeAsync();
    public Task DisposeAsync() => _api.DisposeAsync();

    private Task<HttpResponseMessage> TryLogin(string phone, string password) =>
        _api.Client.PostAsJsonAsync("/api/v1/auth/login", new { phone, password });

    [Fact]
    public async Task Login_accepts_phone_in_any_format_and_returns_role()
    {
        var response = await TryLogin("90 000-00-03", TestUsers.Password);
        var result = (await ApiFixture.ReadAsync<LoginResultDto>(response)).Data!;
        Assert.Equal(Roles.Seller, result.User.Role);

        var me = await _api.NewClient(result.Token).GetAsync("/api/v1/auth/me");
        Assert.Equal(TestUsers.SellerPhone, (await ApiFixture.ReadAsync<MeDto>(me)).Data!.Phone);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_phone_look_the_same()
    {
        var wrong = await TryLogin(TestUsers.SellerPhone, "bad-password");
        var unknown = await TryLogin("+992999999999", "bad-password");
        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (wrong.StatusCode, unknown.StatusCode));
        Assert.Equal((await ApiFixture.ReadAsync<object>(wrong)).Message, (await ApiFixture.ReadAsync<object>(unknown)).Message);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        for (var i = 0; i < 5; i++)
            await TryLogin(TestUsers.SellerPhone, "bad-password");
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryLogin(TestUsers.SellerPhone, TestUsers.Password)).StatusCode);
    }

    [Fact]
    public async Task Without_token_401_and_without_role_403_in_common_format()
    {
        var anonymous = await _api.Client.GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(401, (await ApiFixture.ReadAsync<object>(anonymous)).StatusCode);

        foreach (var phone in new[] { TestUsers.SellerPhone, TestUsers.ManagerPhone })
        {
            var forbidden = await (await _api.LoginAsync(phone)).GetAsync("/api/v1/users");
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal(403, (await ApiFixture.ReadAsync<object>(forbidden)).StatusCode);
        }
    }

    [Fact]
    public async Task Deactivated_employee_loses_access_immediately()
    {
        var admin = await _api.LoginAsync(TestUsers.AdminPhone);
        var seller = await _api.LoginAsync(TestUsers.SellerPhone);
        Assert.Equal(HttpStatusCode.OK, (await seller.GetAsync("/api/v1/auth/me")).StatusCode);

        var update = await admin.PutAsJsonAsync($"/api/v1/users/{TestUsers.SellerId}",
            new UpdateUserDto("Seller", TestUsers.SellerPhone, Roles.Seller, IsActive: false));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await seller.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryLogin(TestUsers.SellerPhone, TestUsers.Password)).StatusCode);
    }

    [Fact]
    public async Task Changing_password_gives_new_token_and_kills_the_old_one()
    {
        var seller = await _api.LoginAsync(TestUsers.SellerPhone);
        var response = await seller.PostAsJsonAsync("/api/v1/auth/change-password",
            new ChangePasswordDto(TestUsers.Password, "new-pass-22"));
        var token = (await ApiFixture.ReadAsync<LoginResultDto>(response)).Data!.Token;

        Assert.Equal(HttpStatusCode.Unauthorized, (await seller.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.NewClient(token).GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Forged_token_is_rejected()
    {
        var good = (await _api.LoginAsync(TestUsers.SellerPhone)).DefaultRequestHeaders.Authorization!.Parameter!;
        var parts = good.Split('.');
        var payload = System.Text.Encoding.UTF8.GetString(
            Microsoft.IdentityModel.Tokens.Base64UrlEncoder.DecodeBytes(parts[1])).Replace("Seller", "Admin");
        parts[1] = Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(payload);
        var response = await _api.NewClient(string.Join('.', parts)).GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
