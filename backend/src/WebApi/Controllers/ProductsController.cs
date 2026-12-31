using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Domain.Enums;

namespace WebApi.Controllers;

[ApiVersion(1)]
public class ProductsController(IProductService products) : ApiControllerBase
{
    /// <summary>Молҳо: ҷустуҷӯ бо код ва ном, филтрҳо</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ProductListItemDto>>> GetList([FromQuery] ProductFilter filter, CancellationToken ct) =>
        Respond(await products.GetListAsync(filter, ct));

    /// <summary>Каталог барои телефон (бе интернет); since — танҳо тағйирот</summary>
    [HttpGet("catalog")]
    public async Task<ActionResult<GenericResponse<CatalogDto>>> GetCatalog(DateTimeOffset? since, CancellationToken ct) =>
        Respond(await products.GetCatalogAsync(since, ct));

    /// <summary>Як мол</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<GenericResponse<ProductDto>>> Get(int id, CancellationToken ct) =>
        Respond(await products.GetAsync(id, ct));

    /// <summary>Моли нав (бо бақияи аввала)</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPost]
    public async Task<ActionResult<GenericResponse<ProductDto>>> Create(CreateProductDto dto, CancellationToken ct) =>
        Respond(await products.CreateAsync(dto, ct));

    /// <summary>Иваз кардани мол ва нарх</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<GenericResponse<ProductDto>>> Update(int id, UpdateProductDto dto, CancellationToken ct) =>
        Respond(await products.UpdateAsync(id, dto, ct));

    /// <summary>Тугмаи зуд (дӯстдошта)</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpPut("{id:int}/favorite")]
    public async Task<ActionResult<GenericResponse<ProductDto>>> SetFavorite(int id, SetFavoriteDto dto, CancellationToken ct) =>
        Respond(await products.SetFavoriteAsync(id, dto, ct));

    /// <summary>Нархи хариди як дона (танҳо Admin): барои молҳое, ки нархи хариди онҳо номаълум аст</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}/cost")]
    public async Task<ActionResult<GenericResponse<ProductDto>>> SetCost(int id, SetCostDto dto, CancellationToken ct) =>
        Respond(await products.SetCostAsync(id, dto, ct));

    /// <summary>Таърихи нарх</summary>
    [Authorize(Roles = Roles.AdminOrManager)]
    [HttpGet("{id:int}/price-history")]
    public async Task<ActionResult<PagedResponse<PriceHistoryDto>>> GetPriceHistory(int id, [FromQuery] PagedQuery page, CancellationToken ct) =>
        Respond(await products.GetPriceHistoryAsync(id, page, ct));
}
