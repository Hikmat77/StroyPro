using Quartz;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;
using Domain.Rules;
using Infrastructure.Jobs;
using Tests.Support;

namespace Tests.Services;

public class MaintenanceTests : SaleTest
{
    private async Task<IReadOnlyList<NotificationDto>> Notifications() =>
        (await Call((INotificationService s) => s.GetListAsync(new NotificationFilter { IsRead = false }, default))).Data!;

    [Fact]
    public async Task Low_stock_is_reported_once_a_day_to_admin_and_manager()
    {
        await NewProduct("Семент", quantity: 2, minStock: 10);
        await NewProduct("Мех", quantity: 50, minStock: 10);
        Assert.Equal(2, await Call((IMaintenanceService s) => s.NotifyLowStockAsync(default)));
        Assert.Equal(0, await Call((IMaintenanceService s) => s.NotifyLowStockAsync(default)));

        var note = Assert.Single(await Notifications());
        Assert.Equal((NotificationKind.LowStock, "Семент — монд 2"), (note.Kind, note.Body));
        await Call((INotificationService s) => s.MarkReadAsync(note.Id, default));
        Assert.Empty(await Notifications());
        User.Become(Roles.Manager);
        Assert.Single(await Notifications());
        await Fails(404, () => Call((INotificationService s) => s.MarkReadAsync(note.Id, default))); // чужое

        Clock.UtcNow = Clock.UtcNow.AddDays(1);
        Assert.Equal(2, await Call((IMaintenanceService s) => s.NotifyLowStockAsync(default)));
    }

    [Fact]
    public async Task Due_debts_remind_about_customers_after_and_suppliers_on_the_day()
    {
        var product = await NewProduct();
        await Sell(Debt(product, 1, 100, await NewCustomer("Саид"), 100, new DateOnly(2027, 1, 3)));
        await Sell(Debt(product, 1, 100, await NewCustomer("Карим"), 100, new DateOnly(2027, 1, 4)));
        var supplier = await NewSupplier("Корвон");
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier,
            [new(product, null, 10, 60)], DebtDueDate: new DateOnly(2027, 1, 4)), default));

        Assert.Equal(4, await Call((IMaintenanceService s) => s.NotifyDueDebtsAsync(default)));
        var notes = await Notifications();
        Assert.Equal("Саид — 100 сомонӣ (аз 03.01.2027)", notes.Single(n => n.Kind == NotificationKind.CustomerDebtDue).Body);
        Assert.Equal("Корвон — 600 сомонӣ (мӯҳлат 04.01.2027)", notes.Single(n => n.Kind == NotificationKind.SupplierDebtDue).Body);
    }

    [Fact]
    public async Task Voided_purchase_does_not_hide_another_debt_that_is_due()
    {
        var product = await NewProduct();
        var supplier = await NewSupplier("Корвон");
        async Task<int> Buy(DateOnly due) => (await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), supplier,
            [new(product, null, 1, 100)], DebtDueDate: due), default))).Data!.Id;
        await Buy(new DateOnly(2027, 1, 3));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1); // первый долг старше: без учёта отмены гасился бы именно он
        var wrong = await Buy(new DateOnly(2027, 2, 1));
        await Call((IPurchaseService s) => s.VoidAsync(wrong, new VoidDocumentDto("Хато"), default));

        await Call((IMaintenanceService s) => s.NotifyDueDebtsAsync(default));
        Assert.Equal("Корвон — 100 сомонӣ (мӯҳлат 03.01.2027)", (await Notifications()).Single().Body);
    }

    [Theory]
    [InlineData(NightlyReportJob.Cron, 17, 0)] // 22:00 Душанбе = 17:00 UTC
    [InlineData(LowStockJob.Cron, 2, 0)]
    [InlineData(DebtDueJob.Cron, 2, 5)]
    public void Jobs_run_by_dushanbe_time(string cron, int utcHour, int utcMinute)
    {
        var trigger = TriggerBuilder.Create().WithCronSchedule(cron, c => c.InTimeZone(ShopClock.TimeZone)).Build();
        var next = trigger.GetFireTimeAfter(new DateTimeOffset(2027, 1, 4, 0, 0, 0, TimeSpan.Zero))!.Value.UtcDateTime;
        Assert.Equal(new DateTime(2027, 1, 4, utcHour, utcMinute, 0), next);
    }

    [Fact]
    public async Task Audit_can_be_filtered_and_returns_json()
    {
        var product = await NewProduct("Семент");
        await Sell(Order(product, 1, 100, Pay(Cash, 100)));
        var page = await Call((IAuditService s) => s.GetListAsync(new AuditFilter { EntityType = "Sale" }, default));
        var entry = Assert.Single(page.Data!);
        Assert.Equal(("Admin", "Create", 100m), (entry.UserName, entry.Action, entry.NewValues!.Value.GetProperty("total").GetDecimal()));
    }
}
