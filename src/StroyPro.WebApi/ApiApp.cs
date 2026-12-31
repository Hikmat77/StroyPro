using Microsoft.AspNetCore.HttpOverrides;
using StroyPro.Application.Common;
using StroyPro.Infrastructure;
using StroyPro.Infrastructure.Jobs;
using StroyPro.WebApi.Extensions;
using StroyPro.WebApi.Middleware;

namespace StroyPro.WebApi;

/// <summary>
/// Сборка приложения вынесена из Program.cs, чтобы тесты запускали настоящий API (Kestrel) со своей базой.
/// </summary>
public static class ApiApp
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

        // Railway сообщает порт в переменной PORT
        var port = Environment.GetEnvironmentVariable("PORT");
        if (!string.IsNullOrWhiteSpace(port))
            builder.WebHost.UseUrls($"http://+:{port}");

        configure?.Invoke(builder);

        builder.Services.AddInfrastructure(builder.Configuration);
        if (builder.Configuration.GetValue("Jobs:Enabled", true))
            builder.Services.AddBackgroundJobs();
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddApiControllers();
        builder.Services.AddFrontendCors(builder.Configuration);
        builder.Services.AddSwaggerWithJwt();
        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });

        var app = builder.Build();

        app.UseForwardedHeaders();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseStatusCodePages(WriteEmptyStatusAsync);
        if (app.Configuration.GetValue("Swagger:Enabled", true))
            app.UseSwaggerPages();
        app.UseCors(ApiExtensions.CorsPolicy);

        app.UseAuthentication();
        app.UseAuthorization();

        // Вход нужен везде, кроме методов с [AllowAnonymous]
        app.MapControllers().RequireAuthorization();
        app.MapHealthChecks("/health");
        return app;
    }

    /// <summary>Ответы без тела (неизвестный адрес, неверный метод) тоже отдаём в едином формате.</summary>
    private static Task WriteEmptyStatusAsync(Microsoft.AspNetCore.Diagnostics.StatusCodeContext context)
    {
        var response = context.HttpContext.Response;
        var message = response.StatusCode switch
        {
            401 => "Аввал ба система ворид шавед",
            403 => "Шумо барои ин амал иҷозат надоред",
            404 => "Ёфт нашуд",
            405 => "Ин усули дархост иҷозат нест",
            415 => "Маълумот бояд дар формати JSON бошад",
            _ => "Дархост иҷро нашуд"
        };
        return response.WriteAsJsonAsync(GenericResponse<object>.Fail(message, response.StatusCode));
    }
}
