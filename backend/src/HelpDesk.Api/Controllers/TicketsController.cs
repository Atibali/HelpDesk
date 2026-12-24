using HelpDesk.Api.Authorization;
using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class TicketsController(ITicketService ticketService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TicketListItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAll(
        [FromQuery] TicketFilterQuery filter,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.GetTicketsAsync(filter, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var result = await ticketService.GetTicketByIdAsync(id, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpGet("{id:int}/history")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TicketAuditLogItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHistory(
        int id,
        [FromQuery] TicketAuditLogFilterQuery filter,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.GetTicketHistoryAsync(id, filter, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ApiResponse<CreateTicketResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.CreateTicketAsync(request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result, StatusCodes.Status201Created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.UpdateTicketAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeStatus(
        int id,
        [FromBody] ChangeTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.ChangeStatusAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost("{id:int}/resolve")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(
        int id,
        [FromBody] ResolveTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.ResolveTicketAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost("{id:int}/reopen")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reopen(
        int id,
        [FromBody] ReopenTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.ReopenTicketAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost("{id:int}/close")]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Close(
        int id,
        [FromBody] CloseTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.CloseTicketAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost("{id:int}/review")]
    [Authorize(Policy = AuthorizationPolicies.ReportingHeadOnly)]
    [ProducesResponseType(typeof(ApiResponse<TicketDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Review(
        int id,
        [FromBody] ReviewTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.ReviewTicketAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost("{id:int}/comments")]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ApiResponse<TicketCommentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddComment(
        int id,
        [FromBody] AddCommentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.AddCommentAsync(id, request, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result, StatusCodes.Status201Created);
    }
}
