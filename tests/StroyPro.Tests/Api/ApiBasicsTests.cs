using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Tests.Support;
using StroyPro.WebApi.Controllers;

namespace StroyPro.Tests.Api;

/// <summary>Контроллер только для тестов: нужен, чтобы вызвать ошибки нарочно.</summary>
[ApiVersion(1)]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
[Route("api/v{version:apiVersion}/test-errors")]
[ApiExplorerSettings(IgnoreApi = true)]
public class TestErrorsController : ApiControllerBase
{
    public record Body([Required(ErrorMessage = "Ном лозим")] string? Name, decimal Amount);

    [HttpGet("crash")]
    public ActionResult Crash() => throw new InvalidOperationException("secret detail");

    [HttpGet("conflict")]
    public ActionResult Clash() => throw BusinessException.Conflict("Аллакай ҳаст");

    [HttpPost("body")]
    public ActionResult Post(Body body) => Ok(body);
}

public class ApiBasicsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Health_is_ok_when_database_answers() =>
        Assert.Equal("Healthy", await api.Client.GetStringAsync("/health"));

    [Fact]
    public async Task Swagger_document_has_jwt_authorize_button()
    {
        var json = await api.Client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("\"securitySchemes\"", json);
        Assert.Contains("\"bearer\"", json);
    }

    [Fact]
    public async Task Unexpected_error_returns_500_without_details()
    {
        var response = await api.Client.GetAsync("/api/v1/test-errors/crash");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("secret detail", text);
        var body = await response.Content.ReadFromJsonAsync<GenericResponse<object>>();
        Assert.False(body!.Success);
        Assert.Equal(500, body.StatusCode);
    }

    [Fact]
    public async Task Business_error_keeps_its_status_and_message()
    {
        var response = await api.Client.GetAsync("/api/v1/test-errors/conflict");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Аллакай ҳаст", (await response.Content.ReadFromJsonAsync<GenericResponse<object>>())!.Message);
    }

    [Fact]
    public async Task Unknown_address_returns_404_in_common_format()
    {
        var response = await api.Client.GetAsync("/api/v1/nothing-here");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(404, (await response.Content.ReadFromJsonAsync<GenericResponse<object>>())!.StatusCode);
    }

    [Fact]
    public async Task Invalid_body_returns_400_with_field_messages()
    {
        var missing = await api.Client.PostAsJsonAsync("/api/v1/test-errors/body", new { amount = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("Ном лозим", (await missing.Content.ReadFromJsonAsync<GenericResponse<object>>())!.Errors);

        var wrongType = await api.Client.PostAsJsonAsync("/api/v1/test-errors/body", new { name = "a", amount = "abc" });
        var errors = (await wrongType.Content.ReadFromJsonAsync<GenericResponse<object>>())!.Errors;
        Assert.Contains("Майдони нодуруст: amount", errors);
    }
}
