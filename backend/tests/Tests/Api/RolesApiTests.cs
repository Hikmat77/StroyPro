using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tests.Support;

namespace Tests.Api;

/// <summary>Кому какой адрес разрешён — проверяем на настоящем HTTP.</summary>
public class RolesApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static readonly string[] AdminOnly =
        ["users", "audit", "stock/verify", "admin/stock/verify"];

    private static readonly string[] ManagerAndAdmin =
    [
        "suppliers", "purchases", "stock/movements", "expenses", "expenses/categories", "cash-movements", "day-close",
        "day-close/preview", "reports/dashboard", "reports/period", "reports/products", "reports/sellers", "reports/charts",
        "notifications", "shopping-list/suggest", "shopping-trips", "customers/debtors"
    ];

    private static readonly string[] Everyone =
    [
        "auth/me", "products", "products/catalog", "categories", "payment-accounts", "customers", "sales",
        "sales/my-shift", "product-requests"
    ];

    [Theory]
    [InlineData(TestUsers.AdminPhone, true, true)]
    [InlineData(TestUsers.ManagerPhone, false, true)]
    [InlineData(TestUsers.SellerPhone, false, false)]
    public async Task Every_address_is_open_only_for_its_roles(string phone, bool admin, bool manager)
    {
        var client = await api.LoginAsync(phone);
        async Task Expect(IEnumerable<string> paths, bool allowed)
        {
            foreach (var path in paths)
                Assert.Equal((path, allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden),
                    (path, (await client.GetAsync($"/api/v1/{path}")).StatusCode));
        }
        await Expect(AdminOnly, admin);
        await Expect(ManagerAndAdmin, manager);
        await Expect(Everyone, true);
    }

    [Fact]
    public async Task Without_token_every_address_is_closed()
    {
        foreach (var path in AdminOnly.Concat(ManagerAndAdmin).Concat(Everyone))
            Assert.Equal((path, HttpStatusCode.Unauthorized), (path, (await api.Client.GetAsync($"/api/v1/{path}")).StatusCode));
    }

    [Fact]
    public async Task Seller_cannot_change_prices_void_sales_or_move_cash()
    {
        var seller = await api.LoginAsync(TestUsers.SellerPhone);
        foreach (var path in new[]
                 {
                     "products", "categories", "payment-accounts", "purchases", "stock/adjust", "sales/1/void", "expenses",
                     "cash-movements", "day-close", "customers/1/adjustments", "suppliers/1/payments", "auth/set-pin", "users"
                 })
            Assert.Equal((path, HttpStatusCode.Forbidden), (path, (await seller.PostAsJsonAsync($"/api/v1/{path}", new { })).StatusCode));
        Assert.Equal(HttpStatusCode.Forbidden, (await seller.PutAsJsonAsync("/api/v1/products/1", new { })).StatusCode);
    }

    [Fact]
    public async Task Purchase_is_voided_by_admin_only_and_expense_also_by_manager()
    {
        var (admin, manager, seller) = (await api.LoginAsync(TestUsers.AdminPhone), await api.LoginAsync(TestUsers.ManagerPhone), await api.LoginAsync(TestUsers.SellerPhone));
        async Task<HttpStatusCode> Void(HttpClient client, string what, string? reason) =>
            (await client.PostAsJsonAsync($"/api/v1/{what}/999999/void", new { reason })).StatusCode;

        Assert.Equal(HttpStatusCode.Forbidden, await Void(seller, "purchases", "Хато"));
        Assert.Equal(HttpStatusCode.Forbidden, await Void(manager, "purchases", "Хато"));
        Assert.Equal(HttpStatusCode.NotFound, await Void(admin, "purchases", "Хато"));
        Assert.Equal(HttpStatusCode.Forbidden, await Void(seller, "expenses", "Хато"));
        Assert.Equal(HttpStatusCode.NotFound, await Void(manager, "expenses", "Хато"));
        foreach (var what in new[] { "purchases", "expenses" })
            foreach (var reason in new[] { null, "", "   " })
                Assert.Equal(HttpStatusCode.BadRequest, await Void(admin, what, reason));
    }

    [Theory]
    [InlineData(TestUsers.ManagerPhone)]
    [InlineData(TestUsers.SellerPhone)]
    public async Task Only_admin_sets_the_cost(string phone)
    {
        var client = await api.LoginAsync(phone);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/v1/products/1/cost", new { cost = 5 })).StatusCode);
    }

    [Fact]
    public async Task Whole_sale_over_http_and_seller_json_has_no_cost()
    {
        var admin = await api.LoginAsync(TestUsers.AdminPhone);
        var created = await admin.PostAsJsonAsync("/api/v1/products", new
        {
            name = "Семент HTTP", categoryId = 1, unit = "Bag", salePrice = 100, minPrice = 90, openingQuantity = 10, openingCost = 61.23
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var productId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetInt32();

        var seller = await api.LoginAsync(TestUsers.SellerPhone);
        var order = new
        {
            clientId = Guid.NewGuid(),
            items = new[] { new { productId, quantity = 2.5, unitPrice = 95 } },
            payments = new[] { new { paymentAccountId = 1, amount = 237.5 } },
            sellerId = TestUsers.AdminId // чужой userId из тела ни на что не влияет
        };
        var first = await seller.PostAsJsonAsync("/api/v1/sales", order);
        var repeat = await seller.PostAsJsonAsync("/api/v1/sales", order);
        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (first.StatusCode, repeat.StatusCode));

        var sale = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal((237.5m, TestUsers.SellerId), (sale.GetProperty("total").GetDecimal(), sale.GetProperty("sellerId").GetInt32()));
        foreach (var path in new[] { $"sales/{sale.GetProperty("id").GetInt32()}", $"products/{productId}", "products", "products/catalog", "sales" })
            Assert.DoesNotContain("61.23", await seller.GetStringAsync($"/api/v1/{path}"));

        var forbiddenVoid = await seller.PostAsJsonAsync($"/api/v1/sales/{sale.GetProperty("id").GetInt32()}/void", new { reason = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenVoid.StatusCode);
    }
}
