using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Tests.Support;

namespace StroyPro.Tests.Services;

public class ReferenceServiceTests : ShopTest
{
    [Fact]
    public async Task New_category_appears_in_the_cached_list_and_duplicates_are_rejected()
    {
        var before = (await Call((ICategoryService s) => s.GetListAsync(false, default))).Data!.Count;
        var created = (await Call((ICategoryService s) => s.CreateAsync(new SaveCategoryDto("Шиша"), default))).Data!;
        Assert.Equal(before + 1, (await Call((ICategoryService s) => s.GetListAsync(false, default))).Data!.Count);
        await Fails(409, () => Call((ICategoryService s) => s.CreateAsync(new SaveCategoryDto("шиша "), default)));

        await Call((ICategoryService s) => s.UpdateAsync(created.Id, new SaveCategoryDto("Шиша", IsActive: false), default));
        Assert.Equal(before, (await Call((ICategoryService s) => s.GetListAsync(false, default))).Data!.Count);
        Assert.Equal(before + 1, (await Call((ICategoryService s) => s.GetListAsync(true, default))).Data!.Count);
    }

    [Fact]
    public async Task Payment_account_can_be_added_and_disabled()
    {
        var created = (await Call((IPaymentAccountService s) => s.CreateAsync(new CreatePaymentAccountDto("Эсхата"), default))).Data!;
        Assert.False(created.IsCash);
        await Call((IPaymentAccountService s) => s.UpdateAsync(created.Id, new UpdatePaymentAccountDto("Эсхата", IsActive: false), default));
        var names = (await Call((IPaymentAccountService s) => s.GetListAsync(false, default))).Data!.Select(a => a.Name);
        Assert.Equal(["Нақд", "Alif", "DC", "Дигар"], names);
    }
}
