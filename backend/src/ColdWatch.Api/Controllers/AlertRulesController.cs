using ColdWatch.Application.Alerts.Services;
using ColdWatch.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController]
[Route("api/v1/alert-rules")]
[Authorize]
public sealed class AlertRulesController(AlertRuleService rules) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeInactive = false, CancellationToken ct = default) =>
        Ok(await rules.ListRulesAsync(includeInactive, ct));

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(AlertRule rule, CancellationToken ct)
    {
        await rules.CreateRuleAsync(rule, ct);
        return StatusCode(StatusCodes.Status201Created, rule);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, AlertRule rule, CancellationToken ct) =>
        Ok(await rules.UpdateRuleAsync(id, rule, ct));
}
