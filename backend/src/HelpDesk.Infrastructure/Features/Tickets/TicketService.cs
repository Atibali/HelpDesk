using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class TicketService(
    IHelpDeskDbContext dbContext,
    HelpDeskDbContext sqlDbContext) : ITicketService
{
    public async Task<ServiceResult<CreateTicketResponse>> CreateTicketAsync(
        CreateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(
                currentUser.Role,
                nameof(UserRole.Employee),
                StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Only employees can create tickets.",
                ServiceErrorType.Forbidden);
        }

        if (!Enum.IsDefined(request.Category))
        {
            return ServiceResult<CreateTicketResponse>.Fail("Invalid ticket category.");
        }

        if (!Enum.IsDefined(request.Priority))
        {
            return ServiceResult<CreateTicketResponse>.Fail("Invalid ticket priority.");
        }

        var title = request.Title?.Trim();
        var description = request.Description?.Trim();

        if (string.IsNullOrWhiteSpace(title) || title.Length < 3)
        {
            return ServiceResult<CreateTicketResponse>.Fail("Title must contain at least 3 characters.");
        }

        if (title.Length > 200)
        {
            return ServiceResult<CreateTicketResponse>.Fail("Title cannot exceed 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(description) || description.Length < 10)
        {
            return ServiceResult<CreateTicketResponse>.Fail("Description must contain at least 10 characters.");
        }

        if (description.Length > 4000)
        {
            return ServiceResult<CreateTicketResponse>.Fail("Description cannot exceed 4000 characters.");
        }

        var employee = await dbContext.Users
            .Include(u => u.Department)
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (employee is null || !employee.IsActive)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Authenticated employee was not found or is inactive.",
                ServiceErrorType.Forbidden);
        }

        if (!employee.DepartmentId.HasValue || employee.Department is null)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Your account is not assigned to a department. Please contact the administrator.",
                ServiceErrorType.Validation);
        }

        if (!employee.Department.IsActive)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Your department is inactive. Please contact the administrator.",
                ServiceErrorType.Validation);
        }

        var sequenceValues = await sqlDbContext.Database
            .SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.TicketNumberSeq AS [Value]")
            .ToListAsync(cancellationToken);
        var sequenceNumber = sequenceValues.Single();

        var nowUtc = DateTime.UtcNow;
        var ticketNumber = $"TKT-{nowUtc.Year}-{sequenceNumber:D5}";

        var ticket = new Ticket
        {
            TicketNumber = ticketNumber,
            Title = title,
            Description = description,
            Category = request.Category,
            Priority = request.Priority,
            Status = TicketStatus.Open,
            ReviewStatus = ReviewStatus.Pending,
            DepartmentId = employee.DepartmentId.Value,
            CreatedByUserId = employee.Id,
            ReopenCount = 0,
            CreatedAtUtc = nowUtc
        };

        dbContext.Tickets.Add(ticket);

        dbContext.TicketAuditLogs.Add(new TicketAuditLog
        {
            Ticket = ticket,
            TicketNumber = ticketNumber,
            ActorUserId = employee.Id,
            ActorName = employee.FullName,
            ActorRole = employee.Role.Name,
            ActionType = AuditActionType.Created,
            Notes = "Ticket created by employee.",
            IsRestricted = false,
            CreatedAtUtc = nowUtc
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var response = new CreateTicketResponse(
            ticket.Id,
            ticket.TicketNumber,
            ticket.Title,
            ticket.Category.ToString(),
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            ticket.CreatedAtUtc);

        return ServiceResult<CreateTicketResponse>.Ok(response, "Ticket created successfully.");
    }

    public async Task<ServiceResult<PagedResult<TicketListItemDto>>> GetTicketsAsync(
        TicketFilterQuery filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var viewer = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (viewer is null || !viewer.IsActive)
        {
            return ServiceResult<PagedResult<TicketListItemDto>>.Fail(
                "Authenticated user account is inactive or not found.",
                ServiceErrorType.Forbidden);
        }

        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = filter.PageSize switch
        {
            < 1 => 10,
            > 50 => 50,
            _ => filter.PageSize
        };

        var query = ApplyVisibilityScope(dbContext.Tickets.AsNoTracking(), viewer);

        if (viewer.RoleId == (int)UserRole.Admin && filter.DepartmentId.HasValue)
        {
            query = query.Where(t => t.DepartmentId == filter.DepartmentId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(t => t.Status == filter.Status.Value);
        }

        if (filter.Category.HasValue)
        {
            query = query.Where(t => t.Category == filter.Category.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(t => t.Priority == filter.Priority.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            query = query.Where(t =>
                t.TicketNumber.ToLower().Contains(term) ||
                t.Title.ToLower().Contains(term) ||
                t.Description.ToLower().Contains(term) ||
                t.CreatedByUser.FullName.ToLower().Contains(term));
        }

        query = ApplySorting(query, filter.SortBy, filter.SortDir);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TicketListItemDto(
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category.ToString(),
                t.Priority.ToString(),
                t.Status.ToString(),
                t.ReviewStatus.ToString(),
                t.DepartmentId,
                t.Department.Name,
                t.CreatedByUserId,
                t.CreatedByUser.FullName,
                t.AssignedToUserId,
                t.AssignedToUser != null ? t.AssignedToUser.FullName : null,
                t.IsQueuedForAssignment,
                t.Attachments.Count,
                t.Comments.Count(c => viewer.RoleId != (int)UserRole.Employee || !c.IsInternalNote),
                t.CreatedAtUtc,
                t.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedResult<TicketListItemDto>>.Ok(
            new PagedResult<TicketListItemDto>(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<TicketDetailDto>> GetTicketByIdAsync(
        int ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var viewer = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (viewer is null || !viewer.IsActive)
        {
            return ServiceResult<TicketDetailDto>.Fail(
                "Authenticated user account is inactive or not found.",
                ServiceErrorType.Forbidden);
        }

        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .Include(t => t.Department)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.ResolvedByUser)
            .Include(t => t.ClosedByUser)
            .Include(t => t.ReviewedByUser)
            .Include(t => t.Attachments)
                .ThenInclude(a => a.UploadedByUser)
            .Include(t => t.Comments)
                .ThenInclude(c => c.AuthorUser)
                    .ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
        {
            return ServiceResult<TicketDetailDto>.Fail("Ticket not found.", ServiceErrorType.NotFound);
        }

        if (!CanViewTicket(ticket, viewer))
        {
            return ServiceResult<TicketDetailDto>.Fail(
                "You do not have permission to view this ticket.",
                ServiceErrorType.Forbidden);
        }

        var isEmployee = viewer.RoleId == (int)UserRole.Employee;
        var isNotClosed = ticket.Status != TicketStatus.Closed;

        var canUploadAttachments = isNotClosed && (
            viewer.RoleId == (int)UserRole.Admin ||
            (viewer.RoleId == (int)UserRole.Employee && ticket.CreatedByUserId == viewer.Id) ||
            (viewer.RoleId == (int)UserRole.SupportTeam && ticket.AssignedToUserId == viewer.Id));

        var canDeleteAttachments = isNotClosed && (
            viewer.RoleId == (int)UserRole.Admin ||
            ticket.Attachments.Any(a => a.UploadedByUserId == viewer.Id));

        var attachments = ticket.Attachments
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
            .ToList();

        var comments = ticket.Comments
            .Where(c => !isEmployee || !c.IsInternalNote)
            .OrderBy(c => c.CreatedAtUtc)
            .Select(c => new TicketCommentDto(
                c.Id,
                c.AuthorUserId,
                c.AuthorUser.FullName,
                c.AuthorUser.Role.Name,
                c.CommentText,
                c.IsInternalNote,
                c.CreatedAtUtc))
            .ToList();

        var detail = new TicketDetailDto(
            ticket.Id,
            ticket.TicketNumber,
            ticket.Title,
            ticket.Description,
            ticket.Category.ToString(),
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            ticket.ReviewStatus.ToString(),
            ticket.DepartmentId,
            ticket.Department.Name,
            ticket.CreatedByUserId,
            ticket.CreatedByUser.FullName,
            ticket.AssignedToUserId,
            ticket.AssignedToUser?.FullName,
            ticket.AssignedAtUtc,
            ticket.IsQueuedForAssignment,
            ticket.QueuedAtUtc,
            ticket.ResolutionNotes,
            ticket.ResolvedByUser?.FullName,
            ticket.ResolvedAtUtc,
            ticket.ClosedByUser?.FullName,
            ticket.ClosedAtUtc,
            ticket.ReopenedAtUtc,
            ticket.ReopenCount,
            ticket.ReviewedByUser?.FullName,
            ticket.ReviewedAtUtc,
            ticket.ReviewRemarks,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            canUploadAttachments,
            canDeleteAttachments,
            attachments,
            comments);

        return ServiceResult<TicketDetailDto>.Ok(detail);
    }

    private static IQueryable<Ticket> ApplyVisibilityScope(IQueryable<Ticket> query, User viewer)
    {
        return viewer.RoleId switch
        {
            (int)UserRole.Admin => query,
            (int)UserRole.ReportingHead => viewer.DepartmentId.HasValue
                ? query.Where(t => t.DepartmentId == viewer.DepartmentId.Value)
                : query.Where(_ => false),
            (int)UserRole.SupportTeam => query.Where(t => t.AssignedToUserId == viewer.Id),
            _ => query.Where(t => t.CreatedByUserId == viewer.Id)
        };
    }

    private static bool CanViewTicket(Ticket ticket, User viewer)
    {
        return viewer.RoleId switch
        {
            (int)UserRole.Admin => true,
            (int)UserRole.ReportingHead => viewer.DepartmentId.HasValue && ticket.DepartmentId == viewer.DepartmentId.Value,
            (int)UserRole.SupportTeam => ticket.AssignedToUserId == viewer.Id,
            _ => ticket.CreatedByUserId == viewer.Id
        };
    }

    private static IQueryable<Ticket> ApplySorting(IQueryable<Ticket> query, string? sortBy, string? sortDir)
    {
        var ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        return sortBy?.Trim().ToLowerInvariant() switch
        {
            "priority" => ascending
                ? query.OrderBy(t => t.Priority).ThenByDescending(t => t.CreatedAtUtc)
                : query.OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAtUtc),
            "updatedat" => ascending
                ? query.OrderBy(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
                : query.OrderByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc),
            "status" => ascending
                ? query.OrderBy(t => t.Status).ThenByDescending(t => t.CreatedAtUtc)
                : query.OrderByDescending(t => t.Status).ThenByDescending(t => t.CreatedAtUtc),
            _ => ascending
                ? query.OrderBy(t => t.CreatedAtUtc)
                : query.OrderByDescending(t => t.CreatedAtUtc)
        };
    }
}
