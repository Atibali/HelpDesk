using HelpDesk.Api.Authorization;
using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.ReportingHead;
using HelpDesk.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/reporting-head")]
[Authorize(Policy = AuthorizationPolicies.ReportingHeadOrAdmin)]
public sealed class ReportingHeadController(IReportingHeadService reportingHeadService) : ControllerBase
{
    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(ApiResponse<ReportingHeadDashboardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken)
    {
        var result = await reportingHeadService.GetDashboardAsync(this.GetCurrentUser(), departmentId, cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("tickets")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ReportingHeadTicketDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTickets(
        [FromQuery] ReviewStatus? reviewStatus,
        [FromQuery] TicketStatus? status,
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var result = await reportingHeadService.GetDepartmentTicketsAsync(
            this.GetCurrentUser(),
            reviewStatus,
            status,
            search,
            departmentId,
            page,
            pageSize,
            cancellationToken);

        return this.ToActionResult(result);
    }
}
