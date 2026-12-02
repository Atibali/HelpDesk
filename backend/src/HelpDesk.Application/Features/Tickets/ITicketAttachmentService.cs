using HelpDesk.Application.Common.Models;

namespace HelpDesk.Application.Features.Tickets;

public interface ITicketAttachmentService
{
    Task<ServiceResult<IReadOnlyList<TicketAttachmentDto>>> GetAttachmentsAsync(
        int ticketId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<TicketAttachmentDto>>> UploadAttachmentsAsync(
        int ticketId,
        IReadOnlyList<FileUploadInput> files,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AttachmentDownloadResult>> DownloadAttachmentAsync(
        int ticketId,
        int attachmentId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<object?>> DeleteAttachmentAsync(
        int ticketId,
        int attachmentId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);
}
