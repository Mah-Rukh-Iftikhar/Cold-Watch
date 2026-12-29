using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/products"), Authorize]
public class ProductsController(MasterDataService svc) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List() => Ok(await svc.ListProducts());
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => Ok(await svc.GetProduct(id));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(ProductDto d)
    {
        var p = await svc.CreateProduct(d);
        return CreatedAtAction(nameof(Get), new { id = p.Id }, p);
    }

    [HttpPut("{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, ProductDto d) => Ok(await svc.UpdateProduct(id, d));
}
