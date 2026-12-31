using AutoMapper;
using Application.DTOs;
using Domain.Entities;

namespace Infrastructure.Mapping;

public class CatalogProfile : Profile
{
    public CatalogProfile()
    {
        CreateMap<Category, CategoryDto>();
        CreateMap<PaymentAccount, PaymentAccountDto>();
        CreateMap<Product, ProductListItemDto>();
        CreateMap<Product, ProductDto>();
        CreateMap<Product, CatalogItemDto>();
        CreateMap<PriceHistory, PriceHistoryDto>()
            .ForCtorParam(nameof(PriceHistoryDto.ChangedByName), o => o.MapFrom(h => h.ChangedBy.FullName));
    }
}
