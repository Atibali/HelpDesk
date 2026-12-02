namespace HelpDesk.Application.Features.Tickets;

public sealed record TicketAttachmentDto(
    int Id,
    int TicketId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    int UploadedByUserId,
    string UploadedByName,
    DateTime CreatedAtUtc);

public sealed record FileUploadInput(
    string FileName,
    string ContentType,
    long Length,
    Func<Stream> OpenReadStream);

public sealed record AttachmentDownloadResult(
    Stream Content,
    string ContentType,
    string FileName);
