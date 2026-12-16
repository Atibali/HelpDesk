using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Common.Options;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelpDesk.Application.Features.Tickets;

public sealed class TicketAttachmentService(
    IHelpDeskDbContext dbContext,
    IFileStorageService fileStorage,
    IOptions<StorageOptions> storageOptions) : ITicketAttachmentService
{
    private const long DefaultMaxSizeBytes = 10 * 1024 * 1024;
    private static readonly string[] DefaultAllowedExtensions =
        [".pdf", ".png", ".jpg", ".jpeg", ".txt", ".log", ".docx", ".xlsx"];

    private readonly StorageOptions _storageOptions = storageOptions.Value;

    public async Task<ServiceResult<IReadOnlyList<TicketAttachmentDto>>> GetAttachmentsAsync(
        int ticketId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail("Ticket not found.", ServiceErrorType.NotFound);
        }

        if (!HasReadAccess(ticket, actor))
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(
                "You do not have permission to view attachments for this ticket.",
                ServiceErrorType.Forbidden);
        }

        var items = await dbContext.TicketAttachments
            .AsNoTracking()
            .Where(a => a.TicketId == ticketId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new TicketAttachmentDto(
                a.Id,
                a.TicketId,
                a.OriginalFileName,
                a.ContentType,
                a.FileSizeBytes,
                a.UploadedByUserId,
                a.UploadedByUser.FullName,
                a.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Ok(items);
    }

    public async Task<ServiceResult<IReadOnlyList<TicketAttachmentDto>>> UploadAttachmentsAsync(
        int ticketId,
        IReadOnlyList<FileUploadInput> files,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail("Select at least one file to upload.");
        }

        var ticket = await dbContext.Tickets
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail("Ticket not found.", ServiceErrorType.NotFound);
        }

        if (!HasUploadAccess(ticket, actor))
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(
                "You do not have permission to upload attachments to this ticket.",
                ServiceErrorType.Forbidden);
        }

        if (ticket.Status == TicketStatus.Closed || ticket.ReviewStatus == ReviewStatus.Rejected)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(
                ticket.ReviewStatus == ReviewStatus.Rejected
                    ? "Attachments cannot be added to a rejected ticket."
                    : "Attachments cannot be added to a closed ticket.");
        }

        var uploader = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == actor.UserId, cancellationToken);

        if (uploader is null || !uploader.IsActive)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(
                "Authenticated user account is inactive or not found.",
                ServiceErrorType.Forbidden);
        }

        var maxFiles = _storageOptions.MaxFilesPerTicket > 0 ? _storageOptions.MaxFilesPerTicket : 5;
        var existingCount = await dbContext.TicketAttachments
            .CountAsync(a => a.TicketId == ticketId, cancellationToken);

        if (existingCount + files.Count > maxFiles)
        {
            return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(
                $"A ticket can have at most {maxFiles} attachments (currently {existingCount}).");
        }

        var (maxSizeBytes, allowedExtensions) = await LoadAttachmentRulesAsync(cancellationToken);

        var validatedFiles = new List<(FileUploadInput File, string SafeName, string Extension, string ContentType)>(files.Count);
        foreach (var file in files)
        {
            var validationError = ValidateFile(file, maxSizeBytes, allowedExtensions, out var safeName, out var ext);
            if (validationError is not null)
            {
                return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Fail(validationError);
            }

            validatedFiles.Add((file, safeName, ext, NormalizeContentType(file.ContentType, ext)));
        }

        var savedPaths = new List<string>();
        var createdEntities = new List<TicketAttachment>();
        var nowUtc = DateTime.UtcNow;

        try
        {
            foreach (var item in validatedFiles)
            {
                var storedFileName = $"{Guid.NewGuid():N}{item.Extension}";
                await using var stream = item.File.OpenReadStream();
                var relativePath = await fileStorage.SaveAsync(
                    ticket.TicketNumber,
                    storedFileName,
                    stream,
                    cancellationToken);

                savedPaths.Add(relativePath);

                var attachment = new TicketAttachment
                {
                    TicketId = ticket.Id,
                    UploadedByUserId = uploader.Id,
                    OriginalFileName = item.SafeName,
                    StoredFileName = storedFileName,
                    StoragePath = relativePath,
                    ContentType = item.ContentType,
                    FileSizeBytes = item.File.Length,
                    CreatedAtUtc = nowUtc
                };

                dbContext.TicketAttachments.Add(attachment);
                createdEntities.Add(attachment);

                dbContext.TicketAuditLogs.Add(new TicketAuditLog
                {
                    TicketId = ticket.Id,
                    TicketNumber = ticket.TicketNumber,
                    ActorUserId = uploader.Id,
                    ActorName = uploader.FullName,
                    ActorRole = uploader.Role.Name,
                    ActionType = AuditActionType.AttachmentAdded,
                    FieldName = "Attachment",
                    NewValue = item.SafeName,
                    Notes = $"Uploaded attachment '{item.SafeName}' ({item.File.Length} bytes).",
                    IsRestricted = false,
                    CreatedAtUtc = nowUtc
                });
            }

            ticket.UpdatedAtUtc = nowUtc;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            foreach (var path in savedPaths)
            {
                await fileStorage.DeleteAsync(path, CancellationToken.None);
            }
            throw;
        }

        var response = createdEntities
            .Select(a => new TicketAttachmentDto(
                a.Id,
                a.TicketId,
                a.OriginalFileName,
                a.ContentType,
                a.FileSizeBytes,
                a.UploadedByUserId,
                uploader.FullName,
                a.CreatedAtUtc))
            .ToList();

        return ServiceResult<IReadOnlyList<TicketAttachmentDto>>.Ok(
            response,
            $"{response.Count} attachment(s) uploaded successfully.");
    }

    public async Task<ServiceResult<AttachmentDownloadResult>> DownloadAttachmentAsync(
        int ticketId,
        int attachmentId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        var attachment = await dbContext.TicketAttachments
            .AsNoTracking()
            .Include(a => a.Ticket)
                .ThenInclude(t => t.Department)
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, cancellationToken);

        if (attachment is null)
        {
            return ServiceResult<AttachmentDownloadResult>.Fail("Attachment not found.", ServiceErrorType.NotFound);
        }

        if (!HasReadAccess(attachment.Ticket, actor))
        {
            return ServiceResult<AttachmentDownloadResult>.Fail(
                "You do not have permission to download this attachment.",
                ServiceErrorType.Forbidden);
        }

        var stream = await fileStorage.OpenReadAsync(attachment.StoragePath, cancellationToken);
        if (stream is null)
        {
            return ServiceResult<AttachmentDownloadResult>.Fail(
                "Attachment file could not be found in storage.",
                ServiceErrorType.NotFound);
        }

        return ServiceResult<AttachmentDownloadResult>.Ok(
            new AttachmentDownloadResult(stream, attachment.ContentType, attachment.OriginalFileName));
    }

    public async Task<ServiceResult<object?>> DeleteAttachmentAsync(
        int ticketId,
        int attachmentId,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        var attachment = await dbContext.TicketAttachments
            .Include(a => a.Ticket)
                .ThenInclude(t => t.Department)
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.TicketId == ticketId, cancellationToken);

        if (attachment is null)
        {
            return ServiceResult<object?>.Fail("Attachment not found.", ServiceErrorType.NotFound);
        }

        if (!HasDeleteAccess(attachment.Ticket, attachment, actor))
        {
            return ServiceResult<object?>.Fail(
                "You do not have permission to delete this attachment.",
                ServiceErrorType.Forbidden);
        }

        if (attachment.Ticket.Status == TicketStatus.Closed || attachment.Ticket.ReviewStatus == ReviewStatus.Rejected)
        {
            return ServiceResult<object?>.Fail(
                attachment.Ticket.ReviewStatus == ReviewStatus.Rejected
                    ? "Attachments cannot be removed from a rejected ticket."
                    : "Attachments cannot be removed from a closed ticket.");
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == actor.UserId, cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var storagePath = attachment.StoragePath;
        var fileName = attachment.OriginalFileName;

        dbContext.TicketAttachments.Remove(attachment);
        attachment.Ticket.UpdatedAtUtc = nowUtc;

        dbContext.TicketAuditLogs.Add(new TicketAuditLog
        {
            TicketId = attachment.TicketId,
            TicketNumber = attachment.Ticket.TicketNumber,
            ActorUserId = actor.UserId,
            ActorName = user?.FullName ?? "User",
            ActorRole = user?.Role.Name ?? actor.Role,
            ActionType = AuditActionType.AttachmentRemoved,
            FieldName = "Attachment",
            OldValue = fileName,
            Notes = $"Removed attachment '{fileName}'.",
            IsRestricted = false,
            CreatedAtUtc = nowUtc
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        await fileStorage.DeleteAsync(storagePath, cancellationToken);

        return ServiceResult<object?>.Ok(null, "Attachment deleted successfully.");
    }

    private static bool HasReadAccess(Ticket ticket, CurrentUserContext actor)
    {
        if (actor.IsAdmin)
        {
            return true;
        }

        if (actor.IsReportingHead)
        {
            return ticket.Department?.ReportingHeadId == actor.UserId;
        }

        if (string.Equals(actor.Role, nameof(UserRole.SupportTeam), StringComparison.OrdinalIgnoreCase))
        {
            return ticket.AssignedToUserId == actor.UserId;
        }

        return ticket.CreatedByUserId == actor.UserId;
    }

    private static bool HasUploadAccess(Ticket ticket, CurrentUserContext actor)
    {
        if (actor.IsAdmin)
        {
            return true;
        }

        if (string.Equals(actor.Role, nameof(UserRole.SupportTeam), StringComparison.OrdinalIgnoreCase))
        {
            return ticket.AssignedToUserId == actor.UserId;
        }

        if (string.Equals(actor.Role, nameof(UserRole.Employee), StringComparison.OrdinalIgnoreCase))
        {
            return ticket.CreatedByUserId == actor.UserId;
        }

        return false;
    }

    private static bool HasDeleteAccess(Ticket ticket, TicketAttachment attachment, CurrentUserContext actor)
    {
        if (actor.IsAdmin)
        {
            return true;
        }

        return attachment.UploadedByUserId == actor.UserId && HasReadAccess(ticket, actor);
    }

    private async Task<(long MaxSizeBytes, HashSet<string> AllowedExtensions)> LoadAttachmentRulesAsync(
        CancellationToken cancellationToken)
    {
        var keys = new[] { SystemSettingKeys.MaxAttachmentSizeBytes, SystemSettingKeys.AllowedAttachmentExtensions };
        var settings = await dbContext.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.SettingKey))
            .ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue, cancellationToken);

        var maxBytes = DefaultMaxSizeBytes;
        if (settings.TryGetValue(SystemSettingKeys.MaxAttachmentSizeBytes, out var rawSize) &&
            long.TryParse(rawSize, out var parsedSize) &&
            parsedSize > 0)
        {
            maxBytes = parsedSize;
        }

        var extensions = new HashSet<string>(DefaultAllowedExtensions, StringComparer.OrdinalIgnoreCase);
        if (settings.TryGetValue(SystemSettingKeys.AllowedAttachmentExtensions, out var rawExts) &&
            !string.IsNullOrWhiteSpace(rawExts))
        {
            var parsed = rawExts
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => e.StartsWith('.') ? e : "." + e)
                .ToList();

            if (parsed.Count > 0)
            {
                extensions = new HashSet<string>(parsed, StringComparer.OrdinalIgnoreCase);
            }
        }

        return (maxBytes, extensions);
    }

    private static string? ValidateFile(
        FileUploadInput file,
        long maxSizeBytes,
        HashSet<string> allowedExtensions,
        out string safeFileName,
        out string extension)
    {
        safeFileName = Path.GetFileName(file.FileName ?? string.Empty).Trim();
        extension = Path.GetExtension(safeFileName);

        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            return "File name is invalid.";
        }

        if (safeFileName.Length > 255)
        {
            return $"File name '{safeFileName}' exceeds 255 characters.";
        }

        if (file.Length <= 0)
        {
            return $"File '{safeFileName}' is empty.";
        }

        if (file.Length > maxSizeBytes)
        {
            var maxMb = Math.Round(maxSizeBytes / (1024d * 1024d), 1);
            return $"File '{safeFileName}' exceeds the maximum allowed size of {maxMb} MB.";
        }

        if (string.IsNullOrWhiteSpace(extension) || !allowedExtensions.Contains(extension))
        {
            return $"File type '{(string.IsNullOrWhiteSpace(extension) ? "unknown" : extension)}' is not allowed for '{safeFileName}'.";
        }

        return null;
    }

    private static string NormalizeContentType(string? contentType, string extension)
    {
        if (!string.IsNullOrWhiteSpace(contentType))
        {
            return contentType;
        }

        return extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".txt" or ".log" => "text/plain",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/octet-stream"
        };
    }
}
