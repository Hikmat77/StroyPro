namespace StroyPro.Application.Common;

/// <summary>Единый формат ответа API.</summary>
public class GenericResponse<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
    public int StatusCode { get; init; }

    public static GenericResponse<T> Ok(T data, string? message = null, int statusCode = 200) =>
        new() { Success = true, Data = data, Message = message, StatusCode = statusCode };

    public static GenericResponse<T> Fail(string message, int statusCode = 400, IReadOnlyList<string>? errors = null) =>
        new() { Success = false, Message = message, StatusCode = statusCode, Errors = errors ?? [] };
}
