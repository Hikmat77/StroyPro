using StroyPro.Application.Common;

namespace StroyPro.WebApi.Middleware;

/// <summary>Превращает исключения в GenericResponse. Детали неожиданных ошибок остаются только в логе.</summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BusinessException ex)
        {
            logger.LogInformation("Business rule rejected {Method} {Path}: {StatusCode} {Reason}",
                context.Request.Method, context.Request.Path, ex.StatusCode, ex.Message);
            await WriteAsync(context, ex.StatusCode, ex.Message);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Клиент сам закрыл соединение: отвечать некому
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteAsync(context, 500, "Хатои дохилии сервер. Баъдтар боз кӯшиш кунед");
        }
    }

    private static async Task WriteAsync(HttpContext context, int statusCode, string message)
    {
        if (context.Response.HasStarted)
            return;
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(GenericResponse<object>.Fail(message, statusCode));
    }
}
