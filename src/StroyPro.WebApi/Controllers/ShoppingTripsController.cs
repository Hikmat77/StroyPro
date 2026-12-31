using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StroyPro.Application.Common;
using StroyPro.Application.DTOs;
using StroyPro.Application.Interfaces;
using StroyPro.Domain.Enums;

namespace StroyPro.WebApi.Controllers;

/// <summary>Рӯйхати харид барои бозори Душанбе</summary>
[ApiVersion(1)]
[Authorize(Roles = Roles.AdminOrManager)]
[Route("api/v{version:apiVersion}/shopping-trips")]
public class ShoppingTripsController(IShoppingTripService trips) : ApiControllerBase
{
    /// <summary>Маслиҳат: чӣ бояд харид (пурсиданд, тамом мешавад, зуд фурӯхта мешавад)</summary>
    [HttpGet("/api/v{version:apiVersion}/shopping-list/suggest")]
    public async Task<ActionResult<GenericResponse<IReadOnlyList<ShoppingSuggestionDto>>>> Suggest(CancellationToken ct) =>
        Respond(await trips.SuggestAsync(ct));

    /// <summary>Ҳамаи рӯйхатҳо</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<TripListItemDto>>> GetList([FromQuery] TripFilter filter, CancellationToken ct) =>
        Respond(await trips.GetListAsync(filter, ct));

    /// <summary>Як рӯйхат</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<TripDto>>> Get(int id, CancellationToken ct) =>
        Respond(await trips.GetAsync(id, ct));

    /// <summary>Рӯйхати нав</summary>
    [HttpPost]
    public async Task<ActionResult<GenericResponse<TripDto>>> Create(CreateTripDto dto, CancellationToken ct) =>
        Respond(await trips.CreateAsync(dto, ct));

    /// <summary>Ном, сана, ҳолат (Done — бозор тамом шуд)</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<TripDto>>> Update(int id, UpdateTripDto dto, CancellationToken ct) =>
        Respond(await trips.UpdateAsync(id, dto, ct));

    /// <summary>Илова кардани сатр</summary>
    [HttpPost("{id:int}/items")]
    public async Task<ActionResult<GenericResponse<TripDto>>> AddItem(int id, TripItemInputDto dto, CancellationToken ct) =>
        Respond(await trips.AddItemAsync(id, dto, ct));

    /// <summary>Қайд: харида шуд</summary>
    [HttpPut("{id:int}/items/{itemId:int}")]
    public async Task<ActionResult<GenericResponse<TripDto>>> UpdateItem(int id, int itemId, UpdateTripItemDto dto, CancellationToken ct) =>
        Respond(await trips.UpdateItemAsync(id, itemId, dto, ct));

    /// <summary>Гирифтани сатр аз рӯйхат</summary>
    [HttpDelete("{id:int}/items/{itemId:int}")]
    public async Task<ActionResult<GenericResponse<TripDto>>> RemoveItem(int id, int itemId, CancellationToken ct) =>
        Respond(await trips.RemoveItemAsync(id, itemId, ct));
}
