using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class ShoppingTests : SaleTest
{
    private static readonly DateOnly Sunday = new(2027, 1, 10);

    private Task<GenericResponse<ProductRequestDto>> Ask(string? text, int? product = null, string? phone = null) =>
        Call((IProductRequestService s) => s.CreateAsync(new CreateProductRequestDto(text, product, phone), default));

    private async Task<IReadOnlyList<ShoppingSuggestionDto>> Suggest() =>
        (await Call((IShoppingTripService s) => s.SuggestAsync(default))).Data!;

    private async Task<TripDto> NewTrip(params TripItemInputDto[] items) =>
        (await Call((IShoppingTripService s) => s.CreateAsync(new CreateTripDto("Корвон", Sunday, items), default))).Data!;

    private Task<ProductRequestStatus> StatusOf(int request) =>
        Query(db => db.ProductRequests.Where(r => r.Id == request).Select(r => r.Status).SingleAsync());

    [Fact]
    public async Task Same_question_increases_the_counter()
    {
        User.Become(Roles.Seller);
        var first = await Ask("Краскаи ҷигарӣ", phone: "931234567");
        var second = await Ask("краска чигари");
        Assert.Equal((201, 200), (first.StatusCode, second.StatusCode));
        Assert.Equal((first.Data!.Id, 2, "+992931234567"), (second.Data!.Id, second.Data.AskCount, second.Data.CustomerPhone));

        var product = await NewProduct("Семент");
        await Ask(null, product);
        Assert.Equal((2, "Семент"), ((await Ask(null, product)).Data!.AskCount, (await Ask(null, product)).Data!.Text));
        await Fails(400, () => Ask("  "));
        await Fails(404, () => Ask(null, 999));
    }

    [Fact]
    public async Task Questions_asked_at_the_same_time_make_one_request()
    {
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Ask("рахи шишагӣ")));
        Assert.Equal(6, (await Query(db => db.ProductRequests.SingleAsync())).AskCount);
    }

    [Fact]
    public async Task Rejected_request_does_not_swallow_a_new_question()
    {
        var old = (await Ask("гилем")).Data!;
        await Call((IProductRequestService s) => s.SetStatusAsync(old.Id, new(ProductRequestStatus.Rejected), default));
        Assert.NotEqual(old.Id, (await Ask("гилем")).Data!.Id);
    }

    [Fact]
    public async Task Suggestion_uses_real_sales_of_30_days_without_voided()
    {
        var product = await NewProduct(quantity: 40);
        await Sell(Order(product, 30, 100, Pay(Cash, 3000)));
        await Void((await Sell(Order(product, 5, 100, Pay(Cash, 500)))).Data!.Id);
        Assert.Equal((10m, 4m, 1m), (await Suggest()).Select(s => (s.InStock!.Value, s.SuggestedQuantity, s.SoldPerDay)).Single());

        Clock.UtcNow = Clock.UtcNow.AddDays(29);
        Assert.Single(await Suggest());
        Clock.UtcNow = Clock.UtcNow.AddDays(1); // продажа вышла за 30 дней
        Assert.Empty(await Suggest());
    }

    [Fact]
    public async Task Trip_from_suggestion_to_purchase()
    {
        var known = await NewProduct("Семент", quantity: 1, minStock: 10);
        var request = (await Ask("Краскаи ҷигарӣ")).Data!;
        var suggestions = await Suggest();
        Assert.Equal(2, suggestions.Count);

        var trip = await NewTrip(suggestions.Select(s => new TripItemInputDto(s.ProductId, s.ProductRequestId, s.Text, s.SuggestedQuantity)).ToArray());
        Assert.Equal(ProductRequestStatus.InShoppingList, await StatusOf(request.Id));
        Assert.Empty(await Suggest()); // всё уже в списке
        await Fails(409, () => NewTrip(new TripItemInputDto(null, request.Id, null, 1)));

        var paint = trip.Items.Single(i => i.ProductRequestId == request.Id);
        var purchase = new CreatePurchaseDto(Guid.NewGuid(), null,
        [
            new(known, null, 20, 60),
            new(null, new NewProductDto(null, "Краскаи ҷигарӣ 5 кг", 2, Unit.Piece, 90, 80), 6, 55, TripItemId: paint.Id)
        ], [Pay(Cash, 1530)], ShoppingTripId: trip.Id);
        await Call((IPurchaseService s) => s.CreateAsync(purchase, default));
        await Call((IPurchaseService s) => s.CreateAsync(purchase, default)); // повтор не удваивает

        var after = (await Call((IShoppingTripService s) => s.GetAsync(trip.Id, default))).Data!;
        Assert.Equal(ShoppingTripStatus.InProgress, after.Status);
        Assert.All(after.Items, i => Assert.True(i.IsBought));
        Assert.Equal([6m, 20m], after.Items.Select(i => i.BoughtQuantity!.Value).Order());
        Assert.NotNull(after.Items.Single(i => i.Id == paint.Id).ProductId);
        Assert.Equal(ProductRequestStatus.Bought, await StatusOf(request.Id));
    }

    [Fact]
    public async Task Not_found_at_the_market_goes_back_to_the_open_list()
    {
        var found = (await Ask("гилем")).Data!;
        var missing = (await Ask("паркет")).Data!;
        var trip = await NewTrip(new(null, found.Id, null, 2), new(null, missing.Id, null, 1), new(null, null, "Арматура", 5, Unit.Ton));
        var item = trip.Items.Single(i => i.ProductRequestId == found.Id);

        await Call((IShoppingTripService s) => s.UpdateItemAsync(trip.Id, item.Id, new UpdateTripItemDto(true, 1.5m, "Корвон, 5-ум"), default));
        await Call((IShoppingTripService s) => s.UpdateAsync(trip.Id, new UpdateTripDto("Корвон", Sunday, ShoppingTripStatus.Done), default));

        Assert.Equal(ProductRequestStatus.Bought, await StatusOf(found.Id));
        Assert.Equal(ProductRequestStatus.Open, await StatusOf(missing.Id));
        await Fails(409, () => Call((IShoppingTripService s) => s.UpdateItemAsync(trip.Id, item.Id, new UpdateTripItemDto(false), default)));
        var list = (await Call((IShoppingTripService s) => s.GetListAsync(new TripFilter(), default))).Data!.Single();
        Assert.Equal((3, 1), (list.ItemsCount, list.BoughtCount));
    }

    [Fact]
    public async Task Items_can_be_added_and_removed()
    {
        var request = (await Ask("гилем")).Data!;
        var trip = await NewTrip(new TripItemInputDto(null, request.Id, null, 1));
        var added = (await Call((IShoppingTripService s) => s.AddItemAsync(trip.Id, new(null, null, "Мех", 3), default))).Data!;
        Assert.Equal(2, added.Items.Count);
        var left = (await Call((IShoppingTripService s) => s.RemoveItemAsync(trip.Id, trip.Items[0].Id, default))).Data!;
        Assert.Equal(["Мех"], left.Items.Select(i => i.Text));
        Assert.Equal(ProductRequestStatus.Open, await StatusOf(request.Id));
    }
}
