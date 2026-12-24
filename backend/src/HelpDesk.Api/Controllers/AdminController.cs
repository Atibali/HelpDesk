using HelpDesk.Api.Authorization;
using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class AdminController(
    IAdminService adminService,
    ISecurityMonitor securityMonitor) : ControllerBase
{
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApiResponse<AdminDashboardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        var result = await adminService.GetDashboardAsync(cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("security-events")]
    [ProducesResponseType(typeof(ApiResponse<SecurityMonitoringSummaryDto>), StatusCodes.Status200OK)]
    public IActionResult GetSecurityEvents(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] string? eventType = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? search = null,
        [FromQuery] int? maxEvents = null)
    {
        var effectivePage = maxEvents.HasValue ? 1 : page;
        var effectivePageSize = maxEvents ?? pageSize;
        var summary = securityMonitor.GetSummary(effectivePage, effectivePageSize, eventType, severity, search);
        return Ok(new ApiResponse<SecurityMonitoringSummaryDto>(true, "Security telemetry retrieved.", summary));
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(ApiResponse<SystemConfigDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        var result = await adminService.GetSystemConfigAsync(cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<SystemConfigDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateSystemConfigRequest request,
        CancellationToken cancellationToken)
    {
        var result = await adminService.UpdateSystemConfigAsync(
            request,
            this.GetCurrentUser().UserId,
            cancellationToken);

        return this.ToActionResult(result);
    }
}
