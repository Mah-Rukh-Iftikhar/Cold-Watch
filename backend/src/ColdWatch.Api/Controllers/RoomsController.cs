using System.Security.Claims;
using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Services;
using ColdWatch.Application.Stock.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/rooms"), Authorize]
public class RoomsController(MasterDataService svc, StockService stock) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> List([FromQuery] int? locationId) => Ok(await svc.ListRooms(locationId));
    [HttpGet("{id:int}")] public async Task<IActionResult> Get(int id) => Ok(await svc.GetRoom(id));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(RoomDto d)
    {
        var r = await svc.CreateRoom(d);
        return CreatedAtAction(nameof(Get), new { id = r.Id }, r);
    }

    [HttpPut("{id:int}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, RoomDto d) => Ok(await svc.UpdateRoom(id, d));

    // Versioned requirements are append-only: there is deliberately no PUT or DELETE here.
    [HttpGet("{id:int}/requirements")]
    public async Task<IActionResult> Requirements(int id) => Ok(await svc.RequirementHistory(id));

    [HttpPost("{id:int}/requirements"), Authorize(Roles = "RegionalManager,Admin")]
    public async Task<IActionResult> AddRequirement(int id, RequirementDto d) =>
        StatusCode(StatusCodes.Status201Created, await svc.AddRequirement(id, d, UserId()));

    // Current contents at any moment, derived only from stock_movement.
    [HttpGet("{id:int}/stock")]
    public async Task<IActionResult> Stock(int id, [FromQuery] DateTimeOffset? asOf) => Ok(await stock.GetRoomStockAsync(id, asOf));

    // Reads the numeric user id from the JWT ("sub"). Works with or without Yahya's ICurrentUserService.
    private int UserId() => int.Parse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? throw new UnauthorizedAccessException("Token has no user id"));
}
