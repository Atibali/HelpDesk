using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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

    /// <summary>
    /// Creates a new IT support ticket for the authenticated employee.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<CreateTicketResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var currentUser = this.GetCurrentUser();

        var result = await ticketService.CreateTicketAsync(
            request,
            currentUser,
            cancellationToken);

        return this.ToActionResult(
            result,
            StatusCodes.Status201Created);
    }
}
