using AutoMapper;
using StroyPro.Application.DTOs;
using StroyPro.Domain.Entities;

namespace StroyPro.Infrastructure.Mapping;

public class CashProfile : Profile
{
    public CashProfile()
    {
        CreateMap<ExpenseCategory, ExpenseCategoryDto>();
        CreateMap<Expense, ExpenseDto>()
            .ForCtorParam(nameof(ExpenseDto.UserName), o => o.MapFrom(e => e.User.FullName));
        CreateMap<CashMovement, CashMovementDto>()
            .ForCtorParam(nameof(CashMovementDto.UserName), o => o.MapFrom(m => m.User.FullName));
        CreateMap<DayClose, DayCloseDto>()
            .ForCtorParam(nameof(DayCloseDto.ClosedByName), o => o.MapFrom(d => d.ClosedBy.FullName))
            .ForMember(d => d.LateCash, o => o.Ignore());
        CreateMap<Notification, NotificationDto>();
    }
}
