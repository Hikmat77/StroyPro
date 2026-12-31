using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;

namespace StroyPro.WebApi.Controllers;

[ApiController]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>HTTP-код ответа всегда равен StatusCode внутри GenericResponse.</summary>
    protected ActionResult<GenericResponse<T>> Respond<T>(GenericResponse<T> response) =>
        StatusCode(response.StatusCode, response);

    protected ActionResult<PagedResponse<T>> Respond<T>(PagedResponse<T> response) =>
        StatusCode(response.StatusCode, response);
}
