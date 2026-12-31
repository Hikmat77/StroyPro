using Application.Common;
using Domain.Rules;

namespace Application.Rules;

/// <summary>Проверки входных чисел: БД молча округлила бы лишние знаки, поэтому отклоняем их сразу.</summary>
public static class Check
{
    private const decimal Max = 100_000_000m;

    public static void Money(decimal amount, string field)
    {
        if (amount < 0 || amount > Max || !Domain.Rules.Money.IsExact(amount))
            throw new BusinessException($"{field}: {Msg.BadMoney}");
    }

    public static void PositiveMoney(decimal amount, string field)
    {
        Money(amount, field);
        if (amount == 0)
            throw new BusinessException($"{field} бояд аз сифр зиёд бошад");
    }

    /// <summary>Себестоимость единицы: до 4 знаков, больше нуля.</summary>
    public static void Cost(decimal cost)
    {
        if (cost <= 0 || cost > Max || Domain.Rules.Money.RoundCost(cost) != cost)
            throw new BusinessException("Нархи харид бояд аз сифр зиёд бошад ва то 4 рақам баъд аз вергул дошта бошад");
    }

    public static void Quantity(decimal quantity, string field = "Миқдор")
    {
        if (quantity <= 0 || quantity > Max || !StockRules.IsExact(quantity))
            throw new BusinessException($"{field} бояд аз сифр зиёд бошад ва то 3 рақам баъд аз вергул дошта бошад");
    }

    public static void QuantityOrZero(decimal quantity, string field)
    {
        if (quantity != 0)
            Quantity(quantity, field);
    }

    public static void Prices(decimal salePrice, decimal minPrice)
    {
        PositiveMoney(salePrice, "Нархи фурӯш");
        Money(minPrice, "Нархи ҳадди ақал");
        if (minPrice > salePrice)
            throw new BusinessException("Нархи ҳадди ақал аз нархи фурӯш зиёд буда наметавонад");
    }

    public static void ClientId(Guid clientId)
    {
        if (clientId == Guid.Empty)
            throw new BusinessException(Msg.ClientIdRequired);
    }
}
