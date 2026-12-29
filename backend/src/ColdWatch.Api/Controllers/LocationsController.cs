using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/locations"), Authorize]
public class LocationsController(MasterDataService svc) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List() => Ok(await svc.ListLocations());
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => Ok(await svc.GetLocation(id));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(LocationDto d)
    {
        var l = await svc.CreateLocation(d);
        return CreatedAtAction(nameof(Get), new { id = l.Id }, l);
    }

    [HttpPut("{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, LocationDto d) => Ok(await svc.UpdateLocation(id, d));
}
