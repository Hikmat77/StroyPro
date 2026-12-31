using AutoMapper;
using StroyPro.Application.DTOs;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Mapping;

public class PurchaseProfile : Profile
{
    public PurchaseProfile()
    {
        CreateMap<PurchaseItem, PurchaseItemDto>()
            .ForCtorParam(nameof(PurchaseItemDto.Unit), o => o.MapFrom(i => i.Product.Unit));
        CreateMap<PurchasePayment, PaymentDto>();
        CreateMap<Purchase, PurchaseDto>()
            .ForCtorParam(nameof(PurchaseDto.UserName), o => o.MapFrom(p => p.User.FullName))
            .ForCtorParam(nameof(PurchaseDto.Items), o => o.MapFrom(p => p.Items.OrderBy(i => i.Id)))
            .ForCtorParam(nameof(PurchaseDto.Payments), o => o.MapFrom(p => p.Payments.OrderBy(x => x.Id)));
        CreateMap<Purchase, PurchaseListItemDto>()
            .ForCtorParam(nameof(PurchaseListItemDto.UserName), o => o.MapFrom(p => p.User.FullName))
            .ForCtorParam(nameof(PurchaseListItemDto.ItemsCount), o => o.MapFrom(p => p.Items.Count));
        CreateMap<StockMovement, StockMovementDto>()
            .ForCtorParam(nameof(StockMovementDto.UserName), o => o.MapFrom(m => m.User.FullName));
    }
}
