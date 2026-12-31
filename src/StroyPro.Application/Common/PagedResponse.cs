namespace StroyPro.Application.Common;

/// <summary>Ответ со списком, разбитым на страницы.</summary>
public class PagedResponse<T> : GenericResponse<IReadOnlyList<T>>
{
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int TotalRecords { get; init; }
    public int TotalPages => PageSize == 0 ? 0 : (TotalRecords + PageSize - 1) / PageSize;

    public static PagedResponse<T> Ok(IReadOnlyList<T> data, int totalRecords, PagedQuery query) => new()
    {
        Success = true,
        StatusCode = 200,
        Data = data,
        TotalRecords = totalRecords,
        PageNumber = query.PageNumber,
        PageSize = query.PageSize
    };
}
