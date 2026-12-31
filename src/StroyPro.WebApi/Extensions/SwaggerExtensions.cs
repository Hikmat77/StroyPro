using Asp.Versioning.ApiExplorer;
using Microsoft.OpenApi;

namespace StroyPro.WebApi.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "StroyPro API",
                Version = "v1",
                Description = "Мағозаи масолеҳи сохтмонӣ: фурӯш, анбор, қарзҳо, ҳисобот"
            });
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Токенро аз /auth/login гузоред (бе калимаи Bearer)"
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });

            foreach (var xml in Directory.GetFiles(AppContext.BaseDirectory, "StroyPro.*.xml"))
                options.IncludeXmlComments(xml);
        });
        return services;
    }

    public static void UseSwaggerPages(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            foreach (var group in app.Services.GetRequiredService<IApiVersionDescriptionProvider>().ApiVersionDescriptions)
                options.SwaggerEndpoint($"/swagger/{group.GroupName}/swagger.json", $"StroyPro {group.GroupName}");
            options.EnablePersistAuthorization();
        });
    }
}
