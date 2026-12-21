using HelpDesk.Api.Authorization;
using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class SupportController(
    ISupportEligibilityService supportService,
    ITicketAssignmentService assignmentService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<SupportOverviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
    {
        var result = await supportService.GetOverviewAsync(cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("eligible")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SupportMemberStatusDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEligible(
        [FromQuery] TicketCategory? category,
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken)
    {
        var candidates = await supportService.GetEligibleCandidatesAsync(category, departmentId, cancellationToken);
        return Ok(new ApiResponse<IReadOnlyList<SupportMemberStatusDto>>(true, "Eligible support members retrieved.", candidates));
    }

    [HttpGet("me")]
    [Authorize(Roles = nameof(UserRole.SupportTeam))]
    [ProducesResponseType(typeof(ApiResponse<SupportMemberStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyStatus(CancellationToken cancellationToken)
    {
        var result = await supportService.GetMyStatusAsync(this.GetCurrentUser().UserId, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("dashboard")]
    [Authorize(Roles = nameof(UserRole.SupportTeam))]
    [ProducesResponseType(typeof(ApiResponse<SupportDashboardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyDashboard(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromQuery] TicketStatus? status,
        [FromQuery] bool activeOnly,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var result = await supportService.GetMyDashboardAsync(
            this.GetCurrentUser().UserId,
            page,
            pageSize,
            status,
            activeOnly,
            search,
            cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("assigned-tickets")]
    [Authorize(Roles = nameof(UserRole.SupportTeam))]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SupportAssignedTicketDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyAssignedTickets(CancellationToken cancellationToken)
    {
        var result = await supportService.GetMyAssignedTicketsAsync(this.GetCurrentUser().UserId, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPatch("me/availability")]
    [Authorize(Roles = nameof(UserRole.SupportTeam))]
    [ProducesResponseType(typeof(ApiResponse<SupportMemberStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMyAvailability(
        [FromBody] UpdateAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportService.UpdateMyAvailabilityAsync(
            this.GetCurrentUser().UserId,
            request.IsAvailable,
            cancellationToken);

        return this.ToActionResult(result);
    }

    [HttpPut("members/{userId:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<SupportMemberStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMemberConfig(
        int userId,
        [FromBody] UpdateSupportMemberConfigRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportService.UpdateMemberConfigAsync(userId, request, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPut("settings")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<SupportCapacitySummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateSupportSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportService.UpdateCapacitySettingsAsync(
            request,
            this.GetCurrentUser().UserId,
            cancellationToken);

        return this.ToActionResult(result);
    }

    [HttpGet("queue")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<AssignmentQueueOverviewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQueue(
        [FromQuery] int queuedPage,
        [FromQuery] int queuedPageSize,
        [FromQuery] int recentLogsPage,
        [FromQuery] int recentLogsPageSize,
        [FromQuery] bool includeRecentLogs,
        CancellationToken cancellationToken)
    {
        var result = await assignmentService.GetQueueOverviewAsync(
            queuedPage,
            queuedPageSize,
            recentLogsPage,
            recentLogsPageSize,
            cancellationToken,
            includeRecentLogs);
        return this.ToActionResult(result);
    }

    [HttpPost("queue/process")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<QueueProcessResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ProcessQueue(CancellationToken cancellationToken)
    {
        var result = await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        return this.ToActionResult(result);
    }
}
