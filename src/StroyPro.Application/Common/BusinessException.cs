namespace StroyPro.Application.Common;

/// <summary>
/// Нарушено бизнес-правило. Текст (на таджикском) увидит пользователь.
/// Исключение, а не код возврата: оно гарантированно откатывает открытую транзакцию.
/// </summary>
public sealed class BusinessException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static BusinessException NotFound(string message) => new(message, 404);
    public static BusinessException Conflict(string message) => new(message, 409);
    public static BusinessException Forbidden(string message) => new(message, 403);
}
