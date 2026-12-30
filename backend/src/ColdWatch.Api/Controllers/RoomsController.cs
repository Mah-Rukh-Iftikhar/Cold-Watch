using ColdWatch.Application.MasterData.Dtos;
using ColdWatch.Application.MasterData.Services;
using ColdWatch.Application.Stock.Services;
using ColdWatch.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/rooms"), Authorize]
public class RoomsController(MasterDataService svc, StockService stock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? locationId)
    {
        if (locationId.HasValue && !User.HasLocationAccess(locationId.Value))
            throw new ForbiddenScopeException($"Access to location {locationId.Value} is forbidden.");

        var rooms = await svc.ListRooms(locationId);
        return Ok(rooms.Where(r => User.HasRoomAccess(r.LocationId, r.Id)).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var room = await svc.GetRoom(id);
        EnsureRoomAccess(room.LocationId, room.Id);
        return Ok(room);
    }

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
    public async Task<IActionResult> Requirements(int id)
    {
        var room = await svc.GetRoom(id);
        EnsureRoomAccess(room.LocationId, room.Id);
        return Ok(await svc.RequirementHistory(id));
    }

    [HttpPost("{id:int}/requirements"), Authorize(Roles = "RegionalManager,Admin")]
    public async Task<IActionResult> AddRequirement(int id, RequirementDto d)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var room = await svc.GetRoom(id);
        EnsureRoomAccess(room.LocationId, room.Id);
        return StatusCode(StatusCodes.Status201Created, await svc.AddRequirement(id, d, userId));
    }

    // Current contents at any moment, derived only from stock_movement.
    [HttpGet("{id:int}/stock")]
    public async Task<IActionResult> Stock(
        int id,
        [FromQuery] DateTimeOffset? asOf,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var room = await svc.GetRoom(id);
        EnsureRoomAccess(room.LocationId, room.Id);
        return Ok(await stock.GetRoomStockAsync(id, asOf, page, pageSize));
    }

    private void EnsureRoomAccess(int locationId, int roomId)
    {
        if (!User.HasRoomAccess(locationId, roomId))
            throw new ForbiddenScopeException($"Access to room {roomId} is forbidden.");
    }
}
