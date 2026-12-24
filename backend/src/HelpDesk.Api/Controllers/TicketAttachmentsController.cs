using HelpDesk.Api.Extensions;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Route("api/tickets/{ticketId:int}/attachments")]
[Authorize]
public sealed class TicketAttachmentsController(ITicketAttachmentService attachmentService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TicketAttachmentDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAll(int ticketId, CancellationToken cancellationToken)
    {
        var result = await attachmentService.GetAttachmentsAsync(ticketId, this.GetCurrentUser(), cancellationToken);
        return this.ToActionResult(result);
    }

    [HttpPost]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TicketAttachmentDto>>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Upload(
        int ticketId,
        [FromForm] List<IFormFile> files,
        CancellationToken cancellationToken)
    {
        var inputs = files
            .Select(f => new FileUploadInput(f.FileName, f.ContentType, f.Length, f.OpenReadStream))
            .ToList();

        var result = await attachmentService.UploadAttachmentsAsync(
            ticketId,
            inputs,
            this.GetCurrentUser(),
            cancellationToken);

        return this.ToActionResult(result, StatusCodes.Status201Created);
    }

    [HttpGet("{attachmentId:int}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        int ticketId,
        int attachmentId,
        CancellationToken cancellationToken)
    {
        var result = await attachmentService.DownloadAttachmentAsync(
            ticketId,
            attachmentId,
            this.GetCurrentUser(),
            cancellationToken);

        if (!result.Succeeded || result.Data is null)
        {
            return this.ToActionResult(result);
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Data.Content, result.Data.ContentType, result.Data.FileName);
    }

    [HttpDelete("{attachmentId:int}")]
    [ProducesResponseType(typeof(ApiResponse<object?>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        int ticketId,
        int attachmentId,
        CancellationToken cancellationToken)
    {
        var result = await attachmentService.DeleteAttachmentAsync(
            ticketId,
            attachmentId,
            this.GetCurrentUser(),
            cancellationToken);

        return this.ToActionResult(result);
    }
}
