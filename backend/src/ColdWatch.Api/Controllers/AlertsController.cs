using ColdWatch.Application.Alerts.Dtos;
using ColdWatch.Application.Alerts.Interfaces;
using ColdWatch.Application.Alerts.Services;
using ColdWatch.Application.Common.Models;
using ColdWatch.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController]
[Route("api/v1/alerts")]
[Authorize(Roles = "Operator,RegionalManager,Admin")]
public sealed class AlertsController(
    AlertQueryService alerts,
    IAlertLifecycleService lifecycle) : ControllerBase
{
    /// <summary>List alerts. Filters are optional. Poll with ?updatedSince=... every minute.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AlertListItemDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] AlertQuery query,
        CancellationToken ct) =>
        Ok(await alerts.ListAsync(query, Scope(), ct));

    /// <summary>One alert with its triggering reading, rule snapshot, acknowledgement and history.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<AlertDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(long id, CancellationToken ct) =>
        Ok(await alerts.GetAsync(id, Scope(), ct));

    [HttpPost("{id:long}/acknowledge")]
    public async Task<IActionResult> Acknowledge(
        long id,
        AcknowledgeAlertRequest request,
        CancellationToken ct)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await alerts.EnsureCanSeeAsync(id, Scope(), ct);

        await lifecycle.AcknowledgeAlertAsync(
            checked((int)id),
            userId,
            request.Note?.Trim(),
            ct);

        return Ok(await alerts.GetAsync(id, Scope(), ct));
    }

    [HttpPost("{id:long}/resolve")]
    public async Task<IActionResult> Resolve(
        long id,
        ResolveAlertRequest request,
        CancellationToken ct)
    {
        if (!User.TryGetUserId(out var userId))
            return Unauthorized();

        await alerts.EnsureCanSeeAsync(id, Scope(), ct);

        // Permission matrix: "Override a resolve check" -> Operator: No.
        if (!string.IsNullOrWhiteSpace(request.OverrideReason)
            && User.IsInRole("Operator"))
        {
            throw new ForbiddenScopeException(
                "Operators cannot override the resolve check.");
        }

        await lifecycle.ResolveAlertAsync(
            checked((int)id),
            userId,
            request.OverrideReason,
            ct);

        return Ok(await alerts.GetAsync(id, Scope(), ct));
    }

    private AlertAccessScope Scope() =>
        new(User.IsInRole("Admin"), User.LocationIds());
}