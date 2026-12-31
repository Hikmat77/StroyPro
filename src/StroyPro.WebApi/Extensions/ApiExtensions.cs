using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;

namespace StroyPro.WebApi.Extensions;

public static class ApiExtensions
{
    public const string CorsPolicy = "Frontend";

    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers()
            .AddApplicationPart(typeof(ApiExtensions).Assembly)
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = InvalidModel);

        services.AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1);
                o.ApiVersionReader = new UrlSegmentApiVersionReader();
                o.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(o =>
            {
                o.GroupNameFormat = "'v'V";
                o.SubstituteApiVersionInUrl = true;
            });
        return services;
    }

    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddPolicy(CorsPolicy, p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        return services;
    }

    private static BadRequestObjectResult InvalidModel(ActionContext context)
    {
        // Ошибки разбора JSON приходят на английском с ключом "$...": заменяем понятным текстом
        var errors = context.ModelState
            .SelectMany(e => e.Value!.Errors.Select(error =>
                e.Key.StartsWith('$') || error.Exception is not null || string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? $"Майдони нодуруст: {e.Key.TrimStart('$', '.')}"
                    : error.ErrorMessage))
            .Distinct()
            .ToList();
        return new BadRequestObjectResult(
            GenericResponse<object>.Fail("Маълумоти фиристодашуда нодуруст аст", 400, errors));
    }
}
