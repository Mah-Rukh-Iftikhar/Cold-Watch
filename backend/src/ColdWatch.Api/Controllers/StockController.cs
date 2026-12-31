using ColdWatch.Application.MasterData.Services;
using ColdWatch.Application.Stock.Dtos;
using ColdWatch.Application.Stock.Services;
using ColdWatch.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/stock-movements"), Authorize(Roles = "Operator,RegionalManager,Admin")]
public class StockController(StockService svc, MasterDataService masterData) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(MovementRequestDto d)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        var room = await masterData.GetRoom(d.RoomId);
        if (!User.HasRoomAccess(room.LocationId, room.Id))
            throw new ForbiddenScopeException($"Access to room {room.Id} is forbidden.");

        return StatusCode(StatusCodes.Status201Created, await svc.RecordAsync(d, userId));
    }
}
