using AutoMapper;
using StroyPro.Application.DTOs;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Mapping;

public class ShoppingProfile : Profile
{
    public ShoppingProfile()
    {
        CreateMap<ProductRequest, ProductRequestDto>()
            .ForCtorParam(nameof(ProductRequestDto.CreatedByName), o => o.MapFrom(r => r.CreatedBy.FullName));
        CreateMap<ShoppingTripItem, TripItemDto>();
        CreateMap<ShoppingTrip, TripDto>()
            .ForCtorParam(nameof(TripDto.CreatedByName), o => o.MapFrom(t => t.CreatedBy.FullName))
            .ForCtorParam(nameof(TripDto.Items), o => o.MapFrom(t => t.Items.OrderBy(i => i.Id)));
        CreateMap<ShoppingTrip, TripListItemDto>()
            .ForCtorParam(nameof(TripListItemDto.ItemsCount), o => o.MapFrom(t => t.Items.Count))
            .ForCtorParam(nameof(TripListItemDto.BoughtCount), o => o.MapFrom(t => t.Items.Count(i => i.IsBought)));
    }
}
