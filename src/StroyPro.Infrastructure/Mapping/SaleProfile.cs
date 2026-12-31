using AutoMapper;
using StroyPro.Application.DTOs;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Mapping;

public class SaleProfile : Profile
{
    public SaleProfile()
    {
        CreateMap<SaleItem, SaleItemDto>();
        CreateMap<SalePayment, PaymentDto>();
        CreateMap<Sale, SaleDto>()
            .ForCtorParam(nameof(SaleDto.CustomerName), o => o.MapFrom(s => s.Customer!.FullName))
            .ForCtorParam(nameof(SaleDto.SellerName), o => o.MapFrom(s => s.Seller.FullName))
            .ForCtorParam(nameof(SaleDto.ApprovedByName), o => o.MapFrom(s => s.ApprovedBy!.FullName))
            .ForCtorParam(nameof(SaleDto.VoidedByName), o => o.MapFrom(s => s.VoidedBy!.FullName))
            .ForCtorParam(nameof(SaleDto.Items), o => o.MapFrom(s => s.Items.OrderBy(i => i.Id)))
            .ForCtorParam(nameof(SaleDto.Payments), o => o.MapFrom(s => s.Payments.OrderBy(p => p.Id)))
            .ForMember(d => d.Warnings, o => o.Ignore());
        CreateMap<Sale, SaleListItemDto>()
            .ForCtorParam(nameof(SaleListItemDto.CustomerName), o => o.MapFrom(s => s.Customer!.FullName))
            .ForCtorParam(nameof(SaleListItemDto.SellerName), o => o.MapFrom(s => s.Seller.FullName))
            .ForCtorParam(nameof(SaleListItemDto.ItemsCount), o => o.MapFrom(s => s.Items.Count));
    }
}
