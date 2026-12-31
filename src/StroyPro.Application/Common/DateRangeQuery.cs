namespace StroyPro.Application.Common;

/// <summary>Список за период: дни магазина включительно.</summary>
public class DateRangeQuery : PagedQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}
