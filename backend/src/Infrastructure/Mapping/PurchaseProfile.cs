using AutoMapper;
using Application.DTOs;
using Domain.Entities;

namespace Infrastructure.Mapping;

public class PurchaseProfile : Profile
{
    public PurchaseProfile()
    {
        CreateMap<PurchaseItem, PurchaseItemDto>()
            .ForCtorParam(nameof(PurchaseItemDto.Unit), o => o.MapFrom(i => i.Product.Unit));
        CreateMap<PurchasePayment, PaymentDto>();
        CreateMap<Purchase, PurchaseDto>()
            .ForCtorParam(nameof(PurchaseDto.UserName), o => o.MapFrom(p => p.User.FullName))
            .ForCtorParam(nameof(PurchaseDto.VoidedByName), o => o.MapFrom(p => p.VoidedBy!.FullName))
            .ForCtorParam(nameof(PurchaseDto.Items), o => o.MapFrom(p => p.Items.OrderBy(i => i.Id)))
            .ForCtorParam(nameof(PurchaseDto.Payments), o => o.MapFrom(p => p.Payments.OrderBy(x => x.Id)))
            .ForMember(d => d.Warnings, o => o.Ignore());
        CreateMap<Purchase, PurchaseListItemDto>()
            .ForCtorParam(nameof(PurchaseListItemDto.UserName), o => o.MapFrom(p => p.User.FullName))
            .ForCtorParam(nameof(PurchaseListItemDto.ItemsCount), o => o.MapFrom(p => p.Items.Count));
        CreateMap<StockMovement, StockMovementDto>()
            .ForCtorParam(nameof(StockMovementDto.UserName), o => o.MapFrom(m => m.User.FullName));
    }
}
