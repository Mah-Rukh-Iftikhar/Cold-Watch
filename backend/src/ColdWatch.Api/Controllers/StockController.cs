using System.Security.Claims;
using ColdWatch.Application.Stock.Dtos;
using ColdWatch.Application.Stock.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController, Route("api/v1/stock-movements"), Authorize(Roles = "Operator,RegionalManager,Admin")]
public class StockController(StockService svc) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Record(MovementRequestDto d)
    {
        var userId = int.Parse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                               ?? throw new UnauthorizedAccessException("Token has no user id"));
        return StatusCode(StatusCodes.Status201Created, await svc.RecordAsync(d, userId));
    }
}
