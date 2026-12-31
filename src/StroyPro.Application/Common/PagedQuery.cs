using System.ComponentModel.DataAnnotations;

namespace StroyPro.Application.Common;

/// <summary>Номер и размер страницы; базовый класс для фильтров списков.</summary>
public class PagedQuery
{
    [Range(1, 1_000_000, ErrorMessage = "Рақами саҳифа бояд аз 1 зиёд бошад")]
    public int PageNumber { get; set; } = 1;

    [Range(1, 200, ErrorMessage = "Андозаи саҳифа бояд аз 1 то 200 бошад")]
    public int PageSize { get; set; } = 20;
}
