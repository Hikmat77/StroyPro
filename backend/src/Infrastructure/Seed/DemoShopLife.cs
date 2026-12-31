using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Infrastructure.Data;

namespace Infrastructure.Seed;

/// <summary>Проживает день за днём: продажи, приходы, долги, расходы и закрытие кассы.</summary>
internal sealed class DemoShopLife(IServiceProvider provider, DemoSeeder.DemoClock clock, DemoSeeder.DemoUser user, DemoSeeder.Staff staff)
{
    private static readonly string[] Names =
    [
        "Саидаҳмад Раҳимов", "Ҷамолиддин Каримов", "Фирӯз Назаров", "Абдуллоҳ Шарипов", "Меҳрубон Сафарова", "Рустам Давлатов",
        "Хуршед Мирзоев", "Нигина Ализода", "Сироҷиддин Холов", "Баҳром Гулов", "Зафар Ятимов", "Мавлуда Раҷабова",
        "Исмоил Қодиров", "Тоҷиддин Зоиров", "Парвиз Ҳасанов", "Умед Сангинов", "Гулнора Азизова", "Далер Маҳмадов",
        "Абдураҳмон Валиев", "Шодӣ Курбонов", "Насим Одинаев", "Латофат Бобоева", "Искандар Нуров", "Маҳмадалӣ Тағоев"
    ];

    private static readonly string[] Villages = ["Лангари Шоҳ", "Сафедорон", "Қалъаи Лаби Об", "Нушор", "Ҷафр", "Шогадоев"];

    private static readonly string[] Requests =
    [
        "Краскаи ҷигарии равшан", "Рахи шишагӣ 5 мм", "Гилеми синтетикӣ", "Паркет", "Душкабина", "Плиткаи тротуар",
        "Насоси амиқ", "Панели офтобӣ", "Дарвозаи тайёр", "Обои 3D", "Мармари табиӣ", "Кондитсионер"
    ];

    private readonly Random _random = new(77);
    private List<Product> _popular = [];
    private int[] _customers = [];
    private int[] _suppliers = [];
    private int _cash, _alif, _dc, _owner;
    private int[] _expenseCategories = [];

    public async Task RunAsync(DateOnly firstDay, DateOnly today, DateTime utcNow, CancellationToken ct)
    {
        await PrepareAsync(ct);
        for (var day = firstDay; day <= today; day = day.AddDays(1))
        {
            foreach (var (minute, action) in PlanDay(day, firstDay, ct).OrderBy(e => e.Minute))
            {
                var at = ShopClock.DayStartUtc(day).AddMinutes(minute).AddSeconds(_random.Next(60));
                if (at >= utcNow)
                    return; // сегодняшний день ещё идёт
                clock.UtcNow = at;
                await action();
            }
        }
    }

    private async Task PrepareAsync(CancellationToken ct)
    {
        await Query(async db =>
        {
            var popularity = DemoCatalog.Build().Where(p => p.Popularity >= 4).ToDictionary(p => p.Name, p => p.Popularity);
            var candidates = await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
            // Ходовые товары встречаются в списке чаще, поэтому и выбираются чаще
            _popular = candidates.Where(p => popularity.ContainsKey(p.Name) && p.Id % 3 == 0)
                .SelectMany(p => Enumerable.Repeat(p, Weight(popularity[p.Name]))).ToList();
            var accounts = await db.PaymentAccounts.ToDictionaryAsync(a => a.Name, a => a.Id, ct);
            (_cash, _alif, _dc, _owner) = (accounts["Нақд"], accounts["Alif"], accounts["DC"], accounts["Пули ака"]);
            _expenseCategories = await db.ExpenseCategories.OrderBy(c => c.SortOrder).Select(c => c.Id).ToArrayAsync(ct);
            return true;
        });

        var customers = new List<int>();
        for (var i = 0; i < Names.Length; i++)
            customers.Add((await Call((ICustomerService s) => s.CreateAsync(new SaveCustomerDto(Names[i],
                i % 6 == 5 ? null : $"+99290111{i:D4}", Villages[i % Villages.Length]), ct))).Id);
        _customers = [.. customers];

        var suppliers = new List<int>();
        foreach (var (name, market) in new[]
                 {
                     ("Ҳоҷӣ Маъруф — семент", "Бозори Корвон"), ("Сантехника Плюс", "Бозори Султони Кабир"),
                     ("Электро Мир", "Бозори Корвон"), ("Оҳанфурӯш Сайфиддин", "Бозори Саховат"), ("Рангҳои Душанбе", "Бозори Султони Кабир")
                 })
            suppliers.Add((await Call((ISupplierService s) => s.CreateAsync(
                new SaveSupplierDto(name, $"+99290222{suppliers.Count:D4}", market), ct))).Id);
        _suppliers = [.. suppliers];

        await Call((ICustomerService s) => s.AdjustAsync(_customers[0], new LedgerAdjustmentInputDto(Guid.NewGuid(), 650, "Қарзи кӯҳна аз дафтар"), ct));
        await Call((ICashMovementService s) => s.CreateAsync(new CreateCashMovementDto(Guid.NewGuid(), CashMovementType.In, 500, "Пули майда барои оғоз"), ct));
    }

    private static int Weight(int popularity) => popularity * popularity / 8;

    private IEnumerable<(int Minute, Func<Task> Action)> PlanDay(DateOnly day, DateOnly firstDay, CancellationToken ct)
    {
        var index = day.DayNumber - firstDay.DayNumber;
        var isFriday = day.DayOfWeek == DayOfWeek.Friday;
        var sales = isFriday ? _random.Next(10, 16) : _random.Next(18, 32);
        for (var i = 0; i < sales; i++)
            yield return (RandomMinute(), () => SellAsync(ct));

        if (index % 6 == 5)
            yield return (13 * 60, () => PurchaseAsync(day, ct));
        if (index % 30 == 8)
        {
            // Один и тот же приход записали дважды: второй отменяем
            yield return (13 * 60, () => PurchaseAsync(day, ct));
            yield return (13 * 60 + 20, () => VoidPurchaseAsync(day, ct));
        }
        if (index % 20 == 4)
            yield return (14 * 60, () => VoidExpenseAsync(day, ct));
        if (index % 3 == 1)
            yield return (17 * 60 + 15, () => CollectDebtAsync(ct));
        if (index % 9 == 7)
            yield return (17 * 60 + 25, () => PaySupplierAsync(ct));
        if (index % 2 == 0)
            yield return (12 * 60 + 30, () => SpendAsync(index, ct));
        if (index % 5 == 2)
            yield return (16 * 60 + 40, () => VoidOneAsync(day, ct));
        if (index % 2 == 1)
            yield return (11 * 60 + 5, () => AskAsync(ct));
        yield return (18 * 60 + 30, () => TakeCashAsync(ct));
        yield return (18 * 60 + 45, () => CloseDayAsync(day, index, ct));
    }

    /// <summary>Больше всего покупателей в 9–11 и 15–17 часов.</summary>
    private int RandomMinute() => _random.Next(10) switch
    {
        < 4 => _random.Next(9 * 60, 11 * 60),
        < 7 => _random.Next(15 * 60, 17 * 60),
        _ => _random.Next(8 * 60, 18 * 60)
    };

    private async Task SellAsync(CancellationToken ct)
    {
        var byManager = _random.Next(6) == 0;
        Become(byManager ? staff.Manager : staff.Sellers[_random.Next(staff.Sellers.Length)], byManager ? Roles.Manager : Roles.Seller);

        var items = Enumerable.Range(0, 1 + _random.Next(4)).Select(_ => _popular[_random.Next(_popular.Count)])
            .DistinctBy(p => p.Id).Select(p =>
            {
                var most = Math.Clamp((int)(400 / p.SalePrice), 1, 25);
                decimal quantity = _random.Next(1, most + 1);
                if (p.Unit is Unit.Kg or Unit.Meter && _random.Next(3) == 0)
                    quantity += 0.5m;
                // Каждый третий торгуется, но не ниже минимальной цены
                var price = _random.Next(3) == 0 ? Money.Round((p.SalePrice + p.MinPrice) / 2) : p.SalePrice;
                return new SaleItemInputDto(p.Id, quantity, price);
            }).ToList();

        var total = items.Sum(i => Money.Line(i.Quantity, i.UnitPrice));
        var kind = _random.Next(100);
        int? customer = null;
        SaleDebtInputDto? debt = null;
        List<PaymentInputDto> payments;
        if (kind < 58)
            payments = [new(_cash, total)];
        else if (kind < 80)
            payments = [new(kind % 2 == 0 ? _alif : _dc, total)];
        else if (kind < 90 && total >= 20)
        {
            var part = Math.Floor(total / 2);
            payments = [new(_cash, part), new(_alif, total - part)];
        }
        else if (kind >= 90)
        {
            customer = _customers[_random.Next(_customers.Length)];
            var part = Math.Floor(total * _random.Next(0, 3) / 4);
            payments = part > 0 ? [new(_cash, part)] : [];
            debt = new SaleDebtInputDto(total - part, ShopClock.ShopDate(clock.UtcNow).AddDays(_random.Next(7, 40)));
        }
        else
            payments = [new(_cash, total)];

        await Call((ISaleService s) => s.CreateAsync(new CreateSaleDto(Guid.NewGuid(), items, payments, 0, customer, debt), ct));
    }

    /// <summary>Ака привёз товар из Душанбе: пополняем то, что закончилось.</summary>
    private async Task PurchaseAsync(DateOnly day, CancellationToken ct)
    {
        Become(staff.Admin, Roles.Admin);
        var ids = _popular.Select(p => p.Id).Distinct().ToArray();
        var low = await Query(db => db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && p.Quantity <= p.MinStock * 2).OrderBy(p => p.Quantity - p.MinStock).Take(25).ToListAsync(ct));
        if (low.Count == 0)
            return;
        var items = low.Select(p => new PurchaseItemInputDto(p.Id, null, Math.Max(5, Math.Ceiling(p.MinStock * 5 - p.Quantity)),
            Money.Round(p.AverageCost * (0.98m + _random.Next(7) / 100m)))).ToList();
        var total = items.Sum(i => Money.Line(i.Quantity, i.UnitCost));
        var paid = Money.Round(total * 0.6m); // деньгами, которые ака взял из кассы вечером
        await Call((IPurchaseService s) => s.CreateAsync(new CreatePurchaseDto(Guid.NewGuid(), _suppliers[_random.Next(_suppliers.Length)],
            items, [new(_owner, paid)], day.AddDays(20), "Аз Душанбе"), ct));
    }

    private async Task VoidPurchaseAsync(DateOnly day, CancellationToken ct)
    {
        Become(staff.Admin, Roles.Admin);
        var id = await Query(db => db.Purchases.Where(p => p.ShopDate == day).Select(p => p.Id).FirstOrDefaultAsync(ct));
        if (id != 0)
            await Call((IPurchaseService s) => s.VoidAsync(id, new VoidDocumentDto("Дубора навишта шуд"), ct));
    }

    private async Task VoidExpenseAsync(DateOnly day, CancellationToken ct)
    {
        Become(staff.Manager, Roles.Manager);
        var id = await Query(db => db.Expenses.Where(e => e.ShopDate == day).Select(e => e.Id).FirstOrDefaultAsync(ct));
        if (id != 0)
            await Call((IExpenseService s) => s.VoidAsync(id, new VoidDocumentDto("Маблағ хато навишта шуд"), ct));
    }

    private async Task CollectDebtAsync(CancellationToken ct)
    {
        Become(staff.Sellers[0], Roles.Seller);
        var debtors = await Query(db => db.Customers.AsNoTracking().Select(c => new { c.Id, Balance = c.Ledger.Sum(e => e.Amount) })
            .Where(c => c.Balance > 0).OrderBy(c => c.Id).ToListAsync(ct));
        foreach (var debtor in debtors.Where(_ => _random.Next(3) == 0).Take(3))
        {
            var amount = _random.Next(2) == 0 ? debtor.Balance : Math.Max(1, Math.Floor(debtor.Balance / 2));
            await Call((ICustomerService s) => s.PayAsync(debtor.Id,
                new LedgerPaymentInputDto(Guid.NewGuid(), _random.Next(3) == 0 ? _dc : _cash, amount, ConfirmOverpayment: true), ct));
        }
    }

    private async Task PaySupplierAsync(CancellationToken ct)
    {
        Become(staff.Admin, Roles.Admin);
        var debt = await Query(db => db.Suppliers.AsNoTracking().Select(s => new { s.Id, Balance = s.Ledger.Sum(e => e.Amount) })
            .Where(s => s.Balance > 0).OrderByDescending(s => s.Balance).FirstOrDefaultAsync(ct));
        if (debt is not null)
            await Call((ISupplierLedgerService s) => s.PayAsync(debt.Id,
                new LedgerPaymentInputDto(Guid.NewGuid(), _alif, Money.Round(debt.Balance * 0.7m)), ct));
    }

    private Task SpendAsync(int index, CancellationToken ct)
    {
        Become(staff.Manager, Roles.Manager);
        // Раз в 30 дней аренда и зарплата, в остальные дни мелочи
        var (category, amount, account) = (index % 30) switch
        {
            0 => (1, 1500m, _alif),
            10 => (2, 2500m, _alif),
            20 => (3, 280m, _cash),
            _ => (index % 4 == 0 ? 0 : 4, (decimal)_random.Next(20, 90), _cash)
        };
        return Call((IExpenseService s) => s.CreateAsync(new CreateExpenseDto(Guid.NewGuid(), _expenseCategories[category], account, amount), ct));
    }

    private async Task VoidOneAsync(DateOnly day, CancellationToken ct)
    {
        Become(staff.Manager, Roles.Manager);
        var id = await Query(db => db.Sales.Where(s => s.ShopDate == day && s.Status == SaleStatus.Completed)
            .OrderBy(s => s.Total).Select(s => s.Id).FirstOrDefaultAsync(ct));
        if (id != 0)
            await Call((ISaleService s) => s.VoidAsync(id, new VoidSaleDto("Муштарӣ молро баргардонд"), ct));
    }

    private Task AskAsync(CancellationToken ct)
    {
        Become(staff.Sellers[1], Roles.Seller);
        // Первые просьбы списка повторяются чаще
        var text = Requests[Math.Min(_random.Next(Requests.Length), _random.Next(Requests.Length))];
        return Call((IProductRequestService s) => s.CreateAsync(new CreateProductRequestDto(text), ct));
    }

    /// <summary>Вечером ака забирает выручку, в кассе остаётся мелочь.</summary>
    private async Task TakeCashAsync(CancellationToken ct)
    {
        Become(staff.Admin, Roles.Admin);
        var expected = (await Call((IDayCloseService s) => s.PreviewAsync(null, ct))).ExpectedCash;
        var amount = Math.Floor((expected - 500) / 100) * 100;
        if (amount >= 500)
            await Call((ICashMovementService s) => s.CreateAsync(
                new CreateCashMovementDto(Guid.NewGuid(), CashMovementType.Out, amount, "Ака пулро гирифт"), ct));
    }

    private async Task CloseDayAsync(DateOnly day, int index, CancellationToken ct)
    {
        Become(staff.Manager, Roles.Manager);
        var expected = (await Call((IDayCloseService s) => s.PreviewAsync(day, ct))).ExpectedCash;
        // Иногда не хватает нескольких сомони, как в жизни
        var counted = Math.Max(0, index % 11 == 4 ? expected - 5 : expected);
        await Call((IDayCloseService s) => s.CloseAsync(new CreateDayCloseDto(counted, day), ct));
    }

    private void Become(AppUser who, string role) => user.Become(who, role);

    private async Task<T> Call<TService, T>(Func<TService, Task<GenericResponse<T>>> action) where TService : notnull
    {
        await using var scope = provider.CreateAsyncScope();
        return (await action(scope.ServiceProvider.GetRequiredService<TService>())).Data!;
    }

    private async Task<T> Query<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = provider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
