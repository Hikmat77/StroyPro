using Microsoft.EntityFrameworkCore;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Entities;

namespace StroyPro.Tests.Support;

/// <summary>Помощники для тестов, где продают.</summary>
public abstract class SaleTest : ShopTest
{
    protected static PaymentInputDto Pay(int account, decimal amount) => new(account, amount);

    protected static CreateSaleDto Order(int product, decimal quantity, decimal price, params PaymentInputDto[] payments) =>
        new(Guid.NewGuid(), [new SaleItemInputDto(product, quantity, price)], payments);

    protected static CreateSaleDto Debt(int product, decimal quantity, decimal price, int customer, decimal debt,
        DateOnly? dueDate = null, params PaymentInputDto[] payments) =>
        Order(product, quantity, price, payments) with { CustomerId = customer, Debt = new SaleDebtInputDto(debt, dueDate) };

    protected Task<GenericResponse<SaleDto>> Sell(CreateSaleDto dto) => Call((ISaleService s) => s.CreateAsync(dto, default));

    protected Task<GenericResponse<SaleDto>> Void(int id, string reason = "Хато") =>
        Call((ISaleService s) => s.VoidAsync(id, new VoidSaleDto(reason), default));

    protected Task<int> NewCustomer(string name = "Саид") => Query(async db =>
    {
        var customer = new Customer { FullName = name, SearchName = name.ToLowerInvariant(), CreatedAt = Clock.UtcNow };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    });

    protected Task<decimal> Balance(int customer) =>
        Query(db => db.CustomerLedger.Where(e => e.CustomerId == customer).SumAsync(e => e.Amount));

    protected Task<int> SalesCount() => Query(db => db.Sales.CountAsync());
}
