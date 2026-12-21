using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Notifications;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class TicketService(
    IHelpDeskDbContext dbContext,
    ITicketNumberGenerator numberGenerator,
    ITicketAssignmentService? assignmentService = null,
    INotificationService? notificationService = null,
    ILogger<TicketService>? logger = null,
    IAppCache? appCache = null) : ITicketService
{
    private void InvalidateCachedViews() => appCache?.Invalidate(
        "dashboards.admin", "dashboards.reporting", "support.overview", "support.dashboard", "support.queue");

    public async Task<ServiceResult<CreateTicketResponse>> CreateTicketAsync(
        CreateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(currentUser.Role, nameof(UserRole.Employee), StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<CreateTicketResponse>.Fail("Only employees can create tickets.", ServiceErrorType.Forbidden);
        }

        if (!Enum.IsDefined(request.Category))
            return ServiceResult<CreateTicketResponse>.Fail("Invalid ticket category.");

        if (!Enum.IsDefined(request.Priority))
            return ServiceResult<CreateTicketResponse>.Fail("Invalid ticket priority.");

        var title = request.Title?.Trim();
        var description = request.Description?.Trim();

        if (string.IsNullOrWhiteSpace(title) || title.Length < 3 || title.Length > 200)
            return ServiceResult<CreateTicketResponse>.Fail("Title must be between 3 and 200 characters.");

        if (string.IsNullOrWhiteSpace(description) || description.Length < 10 || description.Length > 4000)
            return ServiceResult<CreateTicketResponse>.Fail("Description must be between 10 and 4000 characters.");

        var employee = await dbContext.Users
            .Include(u => u.Department)
                .ThenInclude(d => d!.ReportingHead)
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (employee is null || !employee.IsActive)
            return ServiceResult<CreateTicketResponse>.Fail("Authenticated employee was not found or is inactive.", ServiceErrorType.Forbidden);

        if (!employee.DepartmentId.HasValue || employee.Department is null)
            return ServiceResult<CreateTicketResponse>.Fail("Your account is not assigned to a department. Please contact the administrator.");

        if (!employee.Department.IsActive)
            return ServiceResult<CreateTicketResponse>.Fail("Your department is inactive. Please contact the administrator.");

        var reportingHead = employee.Department.ReportingHead;
        var hasAvailableHead = reportingHead is not null &&
                               reportingHead.IsActive &&
                               reportingHead.RoleId == (int)UserRole.ReportingHead;

        var nowUtc = DateTime.UtcNow;
        var ticketNumber = await numberGenerator.NextTicketNumberAsync(nowUtc, cancellationToken);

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
            IsQueuedForAssignment = false,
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
            Notes = hasAvailableHead
                ? "Ticket created by employee and submitted to Reporting Head for approval."
                : "Ticket created by employee. Pending Reporting Head approval; department has no active Reporting Head assigned (flagged for administrator resolution).",
            CreatedAtUtc = nowUtc
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (hasAvailableHead)
        {
            await DispatchNotificationsSafelyAsync(
                ticket.Id,
                [reportingHead!.Id],
                employee.Id,
                NotificationEventType.TicketCreated,
                $"Approval required: {ticket.TicketNumber}",
                $"{employee.FullName} raised \"{ticket.Title}\" ({ticket.Priority} priority) and is awaiting your approval.",
                nowUtc,
                cancellationToken);
        }
        else
        {
            var adminIds = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.IsActive && u.RoleId == (int)UserRole.Admin)
                .Select(u => (int?)u.Id)
                .ToListAsync(cancellationToken);

            await DispatchNotificationsSafelyAsync(
                ticket.Id,
                adminIds,
                employee.Id,
                NotificationEventType.TicketCreated,
                $"{ticket.TicketNumber} needs Reporting Head assignment",
                $"{employee.FullName} in {employee.Department.Name} raised \"{ticket.Title}\", but no active Reporting Head is assigned to review it.",
                nowUtc,
                cancellationToken);
        }

        var responseMessage = hasAvailableHead
            ? "Ticket submitted for Reporting Head approval."
            : "Ticket created and held in Pending Approval. An administrator has been notified to assign a Reporting Head.";

        return ServiceResult<CreateTicketResponse>.Ok(
            new CreateTicketResponse(
                ticket.Id,
                ticket.TicketNumber,
                ticket.Title,
                ticket.Category.ToString(),
                ticket.Priority.ToString(),
                ticket.Status.ToString(),
                ticket.CreatedAtUtc,
                "Unassigned",
                null,
                ticket.ReviewStatus.ToString(),
                !hasAvailableHead),
            responseMessage);
    }

    public async Task<ServiceResult<PagedResult<TicketListItemDto>>> GetTicketsAsync(
        TicketFilterQuery filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var viewer = await LoadActiveUserAsync(currentUser.UserId, cancellationToken);
        if (viewer is null)
            return ServiceResult<PagedResult<TicketListItemDto>>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden);

        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = Math.Clamp(filter.PageSize < 1 ? 10 : filter.PageSize, 1, 50);

        var query = ApplyVisibilityScope(dbContext.Tickets.AsNoTracking(), viewer);

        if (viewer.RoleId == (int)UserRole.Admin && filter.DepartmentId.HasValue)
            query = query.Where(t => t.DepartmentId == filter.DepartmentId.Value);

        if (filter.Status.HasValue)
            query = query.Where(t => t.Status == filter.Status.Value);

        if (filter.ReviewStatus.HasValue)
            query = query.Where(t => t.ReviewStatus == filter.ReviewStatus.Value);

        if (filter.Category.HasValue)
            query = query.Where(t => t.Category == filter.Category.Value);

        if (filter.Priority.HasValue)
            query = query.Where(t => t.Priority == filter.Priority.Value);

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
                t.AssignedToUserId != null ? "Assigned" : (t.IsQueuedForAssignment ? "Queued" : "Unassigned"),
                t.Attachments.Count,
                t.Comments.Count(c => viewer.RoleId != (int)UserRole.Employee || !c.IsInternalNote),
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.ResolvedByUser != null ? t.ResolvedByUser.FullName : null,
                t.ReviewedByUser != null ? t.ReviewedByUser.FullName : null,
                t.ReviewedAtUtc,
                t.ReviewRemarks,
                t.ReviewStatus == ReviewStatus.Pending &&
                (t.Department.ReportingHead == null ||
                 !t.Department.ReportingHead.IsActive ||
                 t.Department.ReportingHead.RoleId != (int)UserRole.ReportingHead),
                t.AssignedToUser != null && t.AssignedToUser.Department != null ? t.AssignedToUser.Department.Name : null,
                t.AssignedToUserId != null && t.AssignedToUser != null && t.AssignedToUser.DepartmentId != null && t.AssignedToUser.DepartmentId != t.DepartmentId))
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedResult<TicketListItemDto>>.Ok(
            new PagedResult<TicketListItemDto>(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<TicketDetailDto>> GetTicketByIdAsync(
        int ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var viewer = await LoadActiveUserAsync(currentUser.UserId, cancellationToken);
        if (viewer is null)
            return ServiceResult<TicketDetailDto>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden);

        var ticket = await LoadTicketDetailsEntityAsync(ticketId, asNoTracking: true, cancellationToken);
        if (ticket is null)
            return ServiceResult<TicketDetailDto>.Fail("Ticket not found.", ServiceErrorType.NotFound);

        if (!CanViewTicket(ticket, viewer))
            return ServiceResult<TicketDetailDto>.Fail("You do not have permission to view this ticket.", ServiceErrorType.Forbidden);

        var queuePosition = await GetQueuePositionAsync(ticket, cancellationToken);
        return ServiceResult<TicketDetailDto>.Ok(MapToDetailDto(ticket, viewer, queuePosition));
    }

    public async Task<ServiceResult<PagedResult<TicketAuditLogItemDto>>> GetTicketHistoryAsync(
        int ticketId,
        TicketAuditLogFilterQuery filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var viewer = await LoadActiveUserAsync(currentUser.UserId, cancellationToken);
        if (viewer is null)
            return ServiceResult<PagedResult<TicketAuditLogItemDto>>.Fail(
                "Authenticated user account is inactive or not found.",
                ServiceErrorType.Forbidden);

        var ticket = await dbContext.Tickets
            .AsNoTracking()
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);

        if (ticket is null)
            return ServiceResult<PagedResult<TicketAuditLogItemDto>>.Fail(
                "Ticket not found.",
                ServiceErrorType.NotFound);

        if (!CanViewTicket(ticket, viewer))
            return ServiceResult<PagedResult<TicketAuditLogItemDto>>.Fail(
                "You do not have permission to view this ticket's history.",
                ServiceErrorType.Forbidden);

        var query = dbContext.TicketAuditLogs
            .AsNoTracking()
            .Where(a => a.TicketId == ticketId);

        if (viewer.RoleId == (int)UserRole.Employee)
            query = query.Where(a => !a.IsRestricted);

        if (filter.ActionType.HasValue)
            query = query.Where(a => a.ActionType == filter.ActionType.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            query = query.Where(a =>
                a.ActorName.ToLower().Contains(term) ||
                (a.Notes != null && a.Notes.ToLower().Contains(term)) ||
                (a.FieldName != null && a.FieldName.ToLower().Contains(term)) ||
                (a.OldValue != null && a.OldValue.ToLower().Contains(term)) ||
                (a.NewValue != null && a.NewValue.ToLower().Contains(term)));
        }

        if (filter.FromUtc.HasValue)
            query = query.Where(a => a.CreatedAtUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            query = query.Where(a => a.CreatedAtUtc <= filter.ToUtc.Value);

        var descending = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        query = descending
            ? query.OrderByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.Id)
            : query.OrderBy(a => a.CreatedAtUtc).ThenBy(a => a.Id);

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new TicketAuditLogItemDto(
                a.Id,
                a.TicketId,
                a.TicketNumber,
                a.ActorUserId,
                a.ActorName,
                a.ActorRole,
                a.ActionType.ToString(),
                a.FieldName,
                a.OldValue,
                a.NewValue,
                a.Notes,
                a.IsRestricted,
                a.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return ServiceResult<PagedResult<TicketAuditLogItemDto>>.Ok(
            new PagedResult<TicketAuditLogItemDto>(items, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<TicketDetailDto>> UpdateTicketAsync(
        int ticketId,
        UpdateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.Category))
            return ServiceResult<TicketDetailDto>.Fail("Invalid ticket category.");

        if (!Enum.IsDefined(request.Priority))
            return ServiceResult<TicketDetailDto>.Fail("Invalid ticket priority.");

        var title = request.Title?.Trim();
        var description = request.Description?.Trim();

        if (string.IsNullOrWhiteSpace(title) || title.Length < 3 || title.Length > 200)
            return ServiceResult<TicketDetailDto>.Fail("Title must be between 3 and 200 characters.");

        if (string.IsNullOrWhiteSpace(description) || description.Length < 10 || description.Length > 4000)
            return ServiceResult<TicketDetailDto>.Fail("Description must be between 10 and 4000 characters.");

        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanEditTicket(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("You cannot edit this ticket in its current state.", ServiceErrorType.Forbidden);

        var now = DateTime.UtcNow;
        var hasChanges = false;
        var updatedFields = new List<string>();

        var priorityOrCategoryChanged = false;

        if (ticket!.Priority != request.Priority)
        {
            AddAudit(ticket, actor!, AuditActionType.PriorityChanged, "Priority",
                ticket.Priority.ToString(), request.Priority.ToString(), "Priority updated.", now);
            ticket.Priority = request.Priority;
            hasChanges = true;
            priorityOrCategoryChanged = true;
            updatedFields.Add("priority");
        }

        if (ticket.Category != request.Category)
        {
            AddAudit(ticket, actor!, AuditActionType.CategoryChanged, "Category",
                ticket.Category.ToString(), request.Category.ToString(), "Category updated.", now);
            ticket.Category = request.Category;
            hasChanges = true;
            priorityOrCategoryChanged = true;
            updatedFields.Add("category");
        }

        if (ticket.Title != title || ticket.Description != description)
        {
            AddAudit(ticket, actor!, AuditActionType.Updated, "Details",
                ticket.Title, title, "Ticket details updated.", now);
            ticket.Title = title;
            ticket.Description = description;
            hasChanges = true;
            updatedFields.Add("ticket details");
        }

        if (hasChanges)
        {
            ticket.UpdatedAtUtc = now;
            AddNotifications(
                ticket,
                [ticket.CreatedByUserId, ticket.AssignedToUserId],
                actor!.Id,
                NotificationEventType.TicketUpdated,
                $"{ticket.TicketNumber} updated",
                $"Ticket {ticket.TicketNumber} was updated by {actor.FullName}. Updated fields: {string.Join(", ", updatedFields)}.",
                now);
            await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

            if (priorityOrCategoryChanged &&
                assignmentService is not null &&
                ticket.IsQueuedForAssignment &&
                !ticket.AssignedToUserId.HasValue &&
                ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired)
            {
                await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
            }
        }

        return await ReloadDetailResultAsync(ticket.Id, actor!, "Ticket updated successfully.", cancellationToken);
    }

    public async Task<ServiceResult<TicketDetailDto>> ChangeStatusAsync(
        int ticketId,
        ChangeTicketStatusRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(request.TargetStatus))
            return ServiceResult<TicketDetailDto>.Fail("Invalid target status.");

        if (request.TargetStatus is TicketStatus.Resolved or TicketStatus.Reopened or TicketStatus.Closed)
            return ServiceResult<TicketDetailDto>.Fail("Use the dedicated resolve, reopen, or close endpoint for this status.");

        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanManageWorkStatus(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("Only assigned support members or administrators can update work status.", ServiceErrorType.Forbidden);

        if (ticket!.ReviewStatus == ReviewStatus.Pending)
            return ServiceResult<TicketDetailDto>.Fail("Ticket must be approved by the Reporting Head before support work can begin.");

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("Rejected tickets cannot be worked on.");

        if (!TicketWorkflowRules.CanTransition(ticket.Status, request.TargetStatus))
            return ServiceResult<TicketDetailDto>.Fail($"Cannot transition ticket from {ticket.Status} to {request.TargetStatus}.");

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;
        ticket.Status = request.TargetStatus;
        ticket.UpdatedAtUtc = now;

        AddAudit(ticket, actor!, AuditActionType.StatusChanged, "Status",
            oldStatus.ToString(), request.TargetStatus.ToString(),
            string.IsNullOrWhiteSpace(request.Note) ? $"Status changed to {request.TargetStatus}." : request.Note.Trim(),
            now);

        AddNotifications(
            ticket,
            [ticket.CreatedByUserId, ticket.AssignedToUserId],
            actor!.Id,
            NotificationEventType.StatusChanged,
            $"{ticket.TicketNumber} status changed to {request.TargetStatus}",
            $"Ticket \"{ticket.Title}\" moved from {oldStatus} to {request.TargetStatus}.",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        return await ReloadDetailResultAsync(ticket.Id, actor!, $"Ticket moved to {request.TargetStatus}.", cancellationToken);
    }

    public async Task<ServiceResult<TicketDetailDto>> ResolveTicketAsync(
        int ticketId,
        ResolveTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var notes = request.ResolutionNotes?.Trim();
        if (string.IsNullOrWhiteSpace(notes) || notes.Length < 5)
            return ServiceResult<TicketDetailDto>.Fail("Resolution notes must be at least 5 characters.");

        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanManageWorkStatus(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("Only assigned support members or administrators can resolve tickets.", ServiceErrorType.Forbidden);

        if (ticket!.ReviewStatus == ReviewStatus.Pending)
            return ServiceResult<TicketDetailDto>.Fail("Ticket must be approved by the Reporting Head before it can be resolved.");

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("Rejected tickets cannot be resolved.");

        if (!TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Resolved))
            return ServiceResult<TicketDetailDto>.Fail($"Cannot resolve a ticket in {ticket.Status} status.");

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.Resolved;
        ticket.ResolutionNotes = notes;
        ticket.ResolvedByUserId = actor!.Id;
        ticket.ResolvedAtUtc = now;
        ticket.IsQueuedForAssignment = false;
        ticket.QueuedAtUtc = null;
        ticket.UpdatedAtUtc = now;

        AddAudit(ticket, actor, AuditActionType.Resolved, "Status",
            oldStatus.ToString(), nameof(TicketStatus.Resolved), notes, now);

        AddNotifications(
            ticket,
            [ticket.CreatedByUserId, ticket.Department.ReportingHeadId],
            actor.Id,
            NotificationEventType.TicketResolved,
            $"{ticket.TicketNumber} resolved",
            $"Ticket \"{ticket.Title}\" was marked Resolved by {actor.FullName}.",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (assignmentService is not null && ticket.AssignedToUserId.HasValue)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        return await ReloadDetailResultAsync(ticket.Id, actor, "Ticket resolved successfully.", cancellationToken);
    }

    public async Task<ServiceResult<TicketDetailDto>> ReopenTicketAsync(
        int ticketId,
        ReopenTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length < 5)
            return ServiceResult<TicketDetailDto>.Fail("A reason of at least 5 characters is required to reopen a ticket.");

        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanReopenTicket(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("You do not have permission to reopen this ticket.", ServiceErrorType.Forbidden);

        if (!TicketWorkflowRules.CanTransition(ticket!.Status, TicketStatus.Reopened))
        {
            var msg = $"Cannot reopen a ticket in {ticket.Status} status.";
            return ServiceResult<TicketDetailDto>.Fail(msg);
        }

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("Rejected tickets cannot be reopened. Please submit a new request.");

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.Reopened;
        ticket.ReopenedAtUtc = now;
        ticket.ReopenCount += 1;
        ticket.ClosedByUserId = null;
        ticket.ClosedAtUtc = null;
        ticket.UpdatedAtUtc = now;

        dbContext.TicketComments.Add(new TicketComment
        {
            TicketId = ticket.Id,
            AuthorUserId = actor!.Id,
            CommentText = $"Reopened: {reason}",
            IsInternalNote = false,
            CreatedAtUtc = now
        });

        AddAudit(ticket, actor, AuditActionType.Reopened, "Status",
            oldStatus.ToString(), nameof(TicketStatus.Reopened), reason, now);

        AddNotifications(
            ticket,
            [ticket.AssignedToUserId, ticket.CreatedByUserId],
            actor.Id,
            NotificationEventType.TicketReopened,
            $"{ticket.TicketNumber} reopened",
            $"Ticket \"{ticket.Title}\" was reopened by {actor.FullName}: {reason}",
            now);

        if (assignmentService is not null)
        {
            await TicketAssignmentService.ExecuteWithAssignmentLockAsync(async () =>
            {
                if (!await CanRetainAssigneeAsync(ticket, cancellationToken))
                {
                    await assignmentService.TryAssignTicketAsync(
                        ticket,
                        previousAssignedUserId: ticket.AssignedToUserId,
                        isReassignment: ticket.AssignedToUserId.HasValue,
                        cancellationToken: cancellationToken);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();
                return true;
            }, cancellationToken);
        }
        else
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();
        }

        return await ReloadDetailResultAsync(ticket.Id, actor, "Ticket reopened successfully.", cancellationToken);
    }

    public async Task<ServiceResult<TicketDetailDto>> CloseTicketAsync(
        int ticketId,
        CloseTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanCloseTicket(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("Support team members cannot close tickets. Only the Reporting Head, Administrator, or ticket creator may close a resolved ticket.", ServiceErrorType.Forbidden);

        if (!TicketWorkflowRules.CanTransition(ticket!.Status, TicketStatus.Closed))
            return ServiceResult<TicketDetailDto>.Fail($"Cannot close a ticket in {ticket.Status} status. Tickets must be Resolved before closing.");

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("Rejected tickets cannot be closed.");

        if (ticket.ReviewStatus == ReviewStatus.Pending)
            return ServiceResult<TicketDetailDto>.Fail("Ticket must be approved by the Reporting Head before it can be worked on and closed.");

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.Closed;
        ticket.ClosedByUserId = actor!.Id;
        ticket.ClosedAtUtc = now;
        ticket.IsQueuedForAssignment = false;
        ticket.QueuedAtUtc = null;
        ticket.UpdatedAtUtc = now;

        var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? "Ticket closed." : request.Remarks.Trim();
        AddAudit(ticket, actor, AuditActionType.Closed, "Status",
            oldStatus.ToString(), nameof(TicketStatus.Closed), remarks, now);

        AddNotifications(
            ticket,
            [ticket.CreatedByUserId, ticket.AssignedToUserId],
            actor.Id,
            NotificationEventType.TicketClosed,
            $"{ticket.TicketNumber} closed",
            $"Ticket \"{ticket.Title}\" has been closed by {actor.FullName}.",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (assignmentService is not null && ticket.AssignedToUserId.HasValue)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        return await ReloadDetailResultAsync(ticket.Id, actor, "Ticket closed successfully.", cancellationToken);
    }

    public async Task<ServiceResult<TicketDetailDto>> ReviewTicketAsync(
        int ticketId,
        ReviewTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        if (request.Decision is not (ReviewStatus.Approved or ReviewStatus.Rejected))
            return ServiceResult<TicketDetailDto>.Fail("Approval decision must be Approved or Rejected.");

        var remarks = request.Remarks?.Trim();
        if (request.Decision == ReviewStatus.Rejected && (string.IsNullOrWhiteSpace(remarks) || remarks.Length < 5))
            return ServiceResult<TicketDetailDto>.Fail("A rejection reason of at least 5 characters is required.");

        return await TicketAssignmentService.ExecuteWithAssignmentLockAsync(
            () => dbContext.ExecuteInSerializableTransactionAsync(
                ct => ReviewTicketCoreAsync(ticketId, request, remarks, currentUser, ct),
                cancellationToken),
            cancellationToken);
    }

    private async Task<ServiceResult<TicketDetailDto>> ReviewTicketCoreAsync(
        int ticketId,
        ReviewTicketRequest request,
        string? remarks,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken)
    {
        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanReviewTicket(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("Only the department's assigned Reporting Head can approve or reject this ticket.", ServiceErrorType.Forbidden);

        if (ticket!.ReviewStatus == ReviewStatus.Approved)
            return ServiceResult<TicketDetailDto>.Fail("This ticket has already been approved.", ServiceErrorType.Conflict);

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("This ticket has already been rejected and cannot be reviewed again.", ServiceErrorType.Conflict);

        if (ticket.ReviewStatus != ReviewStatus.Pending)
            return ServiceResult<TicketDetailDto>.Fail("This ticket is not awaiting Reporting Head approval.");

        if (ticket.Status != TicketStatus.Open)
            return ServiceResult<TicketDetailDto>.Fail("Only open tickets awaiting approval can be approved or rejected.");

        var now = DateTime.UtcNow;
        var previousReview = ticket.ReviewStatus;

        ticket.ReviewStatus = request.Decision;
        ticket.ReviewedByUserId = actor!.Id;
        ticket.ReviewedAtUtc = now;
        ticket.ReviewRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks;
        ticket.UpdatedAtUtc = now;

        var auditNote = string.IsNullOrWhiteSpace(remarks)
            ? $"Ticket {request.Decision.ToString().ToLowerInvariant()} by Reporting Head {actor.FullName}."
            : remarks;

        AddAudit(ticket, actor, AuditActionType.Reviewed, "ReviewStatus",
            previousReview.ToString(), request.Decision.ToString(), auditNote, now);

        if (request.Decision == ReviewStatus.Approved)
        {
            if (assignmentService is not null &&
                !ticket.AssignedToUserId.HasValue &&
                !ticket.IsQueuedForAssignment &&
                ticket.Status == TicketStatus.Open)
            {
                await assignmentService.TryAssignTicketAsync(ticket, cancellationToken: cancellationToken);
            }
        }
        else
        {
            var previousStatus = ticket.Status;
            ticket.Status = TicketStatus.Closed;
            ticket.ClosedByUserId = actor.Id;
            ticket.ClosedAtUtc = now;
            ticket.AssignedToUserId = null;
            ticket.AssignedAtUtc = null;
            ticket.IsQueuedForAssignment = false;
            ticket.QueuedAtUtc = null;

            AddAudit(ticket, actor, AuditActionType.Closed, "Status",
                previousStatus.ToString(), nameof(TicketStatus.Closed), auditNote, now);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<TicketDetailDto>.Fail(
                "This ticket was already reviewed or modified concurrently. Please refresh and check the latest status.",
                ServiceErrorType.Conflict);
        }

        var notifTitle = request.Decision == ReviewStatus.Approved
            ? $"{ticket.TicketNumber} approved"
            : $"{ticket.TicketNumber} rejected";

        var notifBody = request.Decision == ReviewStatus.Approved
            ? $"Your request \"{ticket.Title}\" was approved by {actor.FullName} and is now eligible for support assignment."
            : $"Your request \"{ticket.Title}\" was rejected by {actor.FullName}. Reason: {remarks}";

        await DispatchNotificationsSafelyAsync(
            ticket.Id,
            [ticket.CreatedByUserId],
            actor.Id,
            NotificationEventType.TicketReviewed,
            notifTitle,
            notifBody,
            now,
            cancellationToken);

        var message = request.Decision == ReviewStatus.Rejected
            ? "Ticket request rejected and closed."
            : (ticket.AssignedToUserId.HasValue
                ? "Ticket approved and assigned to support."
                : (ticket.IsQueuedForAssignment
                    ? "Ticket approved and queued for support assignment."
                    : "Ticket approved and eligible for support assignment."));

        return await ReloadDetailResultAsync(ticket.Id, actor, message, cancellationToken);
    }

    public async Task<ServiceResult<TicketCommentDto>> AddCommentAsync(
        int ticketId,
        AddCommentRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var text = request.CommentText?.Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length < 2)
            return ServiceResult<TicketCommentDto>.Fail("Comment must be at least 2 characters.");

        var actor = await LoadActiveUserAsync(currentUser.UserId, cancellationToken);
        if (actor is null)
            return ServiceResult<TicketCommentDto>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden);

        var ticket = await dbContext.Tickets
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null)
            return ServiceResult<TicketCommentDto>.Fail("Ticket not found.", ServiceErrorType.NotFound);

        if (!CanViewTicket(ticket, actor))
            return ServiceResult<TicketCommentDto>.Fail("You do not have permission to comment on this ticket.", ServiceErrorType.Forbidden);

        if (ticket.Status == TicketStatus.Closed || ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketCommentDto>.Fail(
                ticket.ReviewStatus == ReviewStatus.Rejected
                    ? "Comments cannot be added to a rejected ticket."
                    : "Comments cannot be added to a closed ticket.");

        var isInternal = request.IsInternalNote && actor.RoleId != (int)UserRole.Employee;
        var now = DateTime.UtcNow;

        var comment = new TicketComment
        {
            TicketId = ticket.Id,
            AuthorUserId = actor.Id,
            CommentText = text,
            IsInternalNote = isInternal,
            CreatedAtUtc = now
        };

        dbContext.TicketComments.Add(comment);
        ticket.UpdatedAtUtc = now;

        AddAudit(ticket, actor, AuditActionType.CommentAdded, "Comment", null, null,
            isInternal ? "Internal note added." : "Comment added.", now, isInternal);

        AddNotifications(
            ticket,
            isInternal ? [ticket.AssignedToUserId] : [ticket.CreatedByUserId, ticket.AssignedToUserId],
            actor.Id,
            NotificationEventType.CommentAdded,
            isInternal ? $"Internal note on {ticket.TicketNumber}" : $"New comment on {ticket.TicketNumber}",
            $"{actor.FullName} posted a {(isInternal ? "internal note" : "comment")} on \"{ticket.Title}\".",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        return ServiceResult<TicketCommentDto>.Ok(
            new TicketCommentDto(comment.Id, actor.Id, actor.FullName, actor.Role.Name, comment.CommentText, comment.IsInternalNote, comment.CreatedAtUtc),
            "Comment posted.");
    }

    private async Task<User?> LoadActiveUserAsync(int userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        return user is { IsActive: true } ? user : null;
    }

    private async Task<(User? Actor, Ticket? Ticket, ServiceResult<TicketDetailDto>? Error)> LoadTicketForActionAsync(
        int ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken)
    {
        var actor = await LoadActiveUserAsync(currentUser.UserId, cancellationToken);
        if (actor is null)
            return (null, null, ServiceResult<TicketDetailDto>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden));

        var ticket = await dbContext.Tickets
            .Include(t => t.Department)
                .ThenInclude(d => d.ReportingHead)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null)
            return (actor, null, ServiceResult<TicketDetailDto>.Fail("Ticket not found.", ServiceErrorType.NotFound));

        if (!CanViewTicket(ticket, actor))
            return (actor, ticket, ServiceResult<TicketDetailDto>.Fail("You do not have permission to access this ticket.", ServiceErrorType.Forbidden));

        return (actor, ticket, null);
    }

    private async Task<ServiceResult<TicketDetailDto>> ReloadDetailResultAsync(
        int ticketId,
        User actor,
        string message,
        CancellationToken cancellationToken)
    {
        var reloaded = await LoadTicketDetailsEntityAsync(ticketId, asNoTracking: true, cancellationToken);
        var queuePosition = reloaded is not null ? await GetQueuePositionAsync(reloaded, cancellationToken) : null;
        return ServiceResult<TicketDetailDto>.Ok(MapToDetailDto(reloaded!, actor, queuePosition), message);
    }

    private async Task<int?> GetQueuePositionAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        if (!ticket.IsQueuedForAssignment || ticket.AssignedToUserId.HasValue)
            return null;

        var ticketTime = ticket.QueuedAtUtc ?? ticket.CreatedAtUtc;
        var aheadCount = await dbContext.Tickets
            .AsNoTracking()
            .CountAsync(t =>
                t.Id != ticket.Id &&
                t.IsQueuedForAssignment &&
                t.AssignedToUserId == null &&
                (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired) &&
                t.Status != TicketStatus.Resolved &&
                t.Status != TicketStatus.Closed &&
                ((int)t.Priority > (int)ticket.Priority ||
                 ((int)t.Priority == (int)ticket.Priority &&
                  ((t.QueuedAtUtc ?? t.CreatedAtUtc) < ticketTime ||
                   ((t.QueuedAtUtc ?? t.CreatedAtUtc) == ticketTime &&
                    (t.CreatedAtUtc < ticket.CreatedAtUtc ||
                     (t.CreatedAtUtc == ticket.CreatedAtUtc && t.Id < ticket.Id)))))),
                cancellationToken);

        return aheadCount + 1;
    }

    private async Task<bool> CanRetainAssigneeAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        if (!ticket.AssignedToUserId.HasValue)
            return false;

        var assignee = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == ticket.AssignedToUserId.Value, cancellationToken);

        if (assignee is null || !assignee.IsActive || assignee.RoleId != (int)UserRole.SupportTeam)
            return false;

        if (assignee.Department is not null && !assignee.Department.IsActive)
            return false;

        var profile = assignee.SupportProfile;
        var isAvailable = profile?.IsAvailable ?? true;
        var isEligible = profile?.IsEligibleForAutoAssign ?? true;
        if (!isAvailable || !isEligible)
            return false;

        if (profile is null || !profile.HasSkill(ticket.Category))
            return false;

        if (assignee.DepartmentId != ticket.DepartmentId && !profile.CanHandleCrossDepartment)
            return false;

        var maxCap = profile.MaxActiveTickets > 0 ? profile.MaxActiveTickets : 3;
        var otherActive = await dbContext.Tickets
            .AsNoTracking()
            .CountAsync(t =>
                t.Id != ticket.Id &&
                t.AssignedToUserId == assignee.Id &&
                SupportEligibilityService.ActiveWorkloadStatuses.Contains(t.Status),
                cancellationToken);

        return otherActive < maxCap;
    }

    private Task<Ticket?> LoadTicketDetailsEntityAsync(int ticketId, bool asNoTracking, CancellationToken cancellationToken)
    {
        var query = asNoTracking ? dbContext.Tickets.AsNoTracking() : dbContext.Tickets.AsQueryable();

        return query
            .Include(t => t.Department)
                .ThenInclude(d => d.ReportingHead)
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser!)
                .ThenInclude(u => u.Department)
            .Include(t => t.ResolvedByUser)
            .Include(t => t.ClosedByUser)
            .Include(t => t.ReviewedByUser)
            .Include(t => t.Attachments).ThenInclude(a => a.UploadedByUser)
            .Include(t => t.Comments).ThenInclude(c => c.AuthorUser).ThenInclude(u => u.Role)
            .Include(t => t.AssignmentLogs).ThenInclude(l => l.AssignedToUser)
            .Include(t => t.AssignmentLogs).ThenInclude(l => l.PreviousAssignedToUser)
            .Include(t => t.AuditLogs)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
    }

    private static TicketDetailDto MapToDetailDto(Ticket ticket, User viewer, int? queuePosition = null)
    {
        var isEmployee = viewer.RoleId == (int)UserRole.Employee;
        var isEditableState = ticket.Status != TicketStatus.Closed && ticket.ReviewStatus != ReviewStatus.Rejected;

        var canUploadAttachments = isEditableState && (
            viewer.RoleId == (int)UserRole.Admin ||
            (isEmployee && ticket.CreatedByUserId == viewer.Id) ||
            (viewer.RoleId == (int)UserRole.SupportTeam && ticket.AssignedToUserId == viewer.Id));

        var canDeleteAttachments = isEditableState && (
            viewer.RoleId == (int)UserRole.Admin ||
            ticket.Attachments.Any(a => a.UploadedByUserId == viewer.Id));

        var actions = new TicketAvailableActionsDto(
            CanUpdateDetails: CanEditTicket(ticket, viewer),
            CanStartWork: ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired &&
                          CanManageWorkStatus(ticket, viewer) &&
                          TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.InProgress),
            CanResolve: ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired &&
                        CanManageWorkStatus(ticket, viewer) &&
                        TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Resolved),
            CanReopen: ticket.ReviewStatus != ReviewStatus.Rejected &&
                       CanReopenTicket(ticket, viewer) &&
                       TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Reopened),
            CanClose: CanCloseTicket(ticket, viewer) &&
                      TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Closed) &&
                      ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired,
            CanComment: isEditableState && CanViewTicket(ticket, viewer),
            CanPostInternalNote: isEditableState && viewer.RoleId != (int)UserRole.Employee,
            CanReview: ticket.ReviewStatus == ReviewStatus.Pending &&
                       ticket.Status == TicketStatus.Open &&
                       CanReviewTicket(ticket, viewer));

        var attachments = ticket.Attachments
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new TicketAttachmentDto(
                a.Id, a.TicketId, a.OriginalFileName, a.ContentType, a.FileSizeBytes,
                a.UploadedByUserId, a.UploadedByUser.FullName, a.CreatedAtUtc))
            .ToList();

        var comments = ticket.Comments
            .Where(c => !isEmployee || !c.IsInternalNote)
            .OrderBy(c => c.CreatedAtUtc)
            .Select(c => new TicketCommentDto(
                c.Id, c.AuthorUserId, c.AuthorUser.FullName, c.AuthorUser.Role.Name,
                c.CommentText, c.IsInternalNote, c.CreatedAtUtc))
            .ToList();

        var assignmentLogs = ticket.AssignmentLogs
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenByDescending(l => l.Id)
            .Select(l => new AssignmentLogItemDto(
                l.Id,
                l.TicketId,
                ticket.TicketNumber,
                l.EventType.ToString(),
                l.AssignedToUser?.FullName,
                l.PreviousAssignedToUser?.FullName,
                l.Reason,
                l.SupportWorkloadAtTime,
                l.CreatedAtUtc))
            .ToList();

        var approvalHistory = ticket.AuditLogs
            .Where(a => !a.IsRestricted && a.ActionType is AuditActionType.Created or AuditActionType.Reviewed)
            .OrderBy(a => a.CreatedAtUtc)
            .ThenBy(a => a.Id)
            .Select(a => new TicketApprovalHistoryItemDto(
                a.Id,
                a.ActionType.ToString(),
                a.ActorName,
                a.ActorRole,
                a.OldValue,
                a.NewValue,
                a.Notes,
                a.CreatedAtUtc))
            .ToList();

        var hasActiveHead = ticket.Department.ReportingHead is not null &&
                            ticket.Department.ReportingHead.IsActive &&
                            ticket.Department.ReportingHead.RoleId == (int)UserRole.ReportingHead;

        var assignedToDepartmentName = ticket.AssignedToUser?.Department?.Name;
        var isCrossDepartmentAssigned = ticket.AssignedToUserId.HasValue &&
                                        ticket.AssignedToUser?.DepartmentId is not null &&
                                        ticket.AssignedToUser.DepartmentId != ticket.DepartmentId;

        return new TicketDetailDto(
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
            ticket.AssignedToUserId.HasValue ? "Assigned" : (ticket.IsQueuedForAssignment ? "Queued" : "Unassigned"),
            queuePosition,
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
            actions,
            attachments,
            comments,
            assignmentLogs,
            ticket.ReviewedByUserId,
            ticket.Department.ReportingHeadId,
            ticket.Department.ReportingHead?.FullName,
            ticket.ReviewStatus == ReviewStatus.Pending && !hasActiveHead,
            approvalHistory,
            assignedToDepartmentName,
            isCrossDepartmentAssigned);
    }

    private void AddAudit(
        Ticket ticket,
        User actor,
        AuditActionType action,
        string? field,
        string? oldVal,
        string? newVal,
        string? notes,
        DateTime whenUtc,
        bool isRestricted = false)
    {
        dbContext.TicketAuditLogs.Add(new TicketAuditLog
        {
            TicketId = ticket.Id,
            TicketNumber = ticket.TicketNumber,
            ActorUserId = actor.Id,
            ActorName = actor.FullName,
            ActorRole = actor.Role.Name,
            ActionType = action,
            FieldName = field,
            OldValue = oldVal,
            NewValue = newVal,
            Notes = notes,
            IsRestricted = isRestricted,
            CreatedAtUtc = whenUtc
        });
    }

    private void AddNotifications(
        Ticket ticket,
        IEnumerable<int?> recipientIds,
        int excludeUserId,
        NotificationEventType eventType,
        string title,
        string message,
        DateTime whenUtc)
    {
        var seen = new HashSet<int>();
        foreach (var id in recipientIds)
        {
            if (!id.HasValue || id.Value == excludeUserId || !seen.Add(id.Value))
                continue;

            dbContext.Notifications.Add(new Notification
            {
                RecipientUserId = id.Value,
                Ticket = ticket,
                EventType = eventType,
                Title = title,
                Message = message,
                CreatedAtUtc = whenUtc
            });
        }
    }

    private async Task DispatchNotificationsSafelyAsync(
        int ticketId,
        IEnumerable<int?> recipientIds,
        int excludeUserId,
        NotificationEventType eventType,
        string title,
        string message,
        DateTime whenUtc,
        CancellationToken cancellationToken)
    {
        var ids = recipientIds.ToList();
        if (ids.Count == 0)
            return;

        try
        {
            if (notificationService is not null)
            {
                await notificationService.SendTicketNotificationsAsync(
                    ticketId,
                    ids,
                    excludeUserId,
                    eventType,
                    title,
                    message,
                    whenUtc,
                    cancellationToken);
                return;
            }

            var seen = new HashSet<int>();
            var created = new List<Notification>();
            foreach (var id in ids)
            {
                if (!id.HasValue || id.Value == excludeUserId || !seen.Add(id.Value))
                    continue;

                created.Add(new Notification
                {
                    RecipientUserId = id.Value,
                    TicketId = ticketId,
                    EventType = eventType,
                    Title = title,
                    Message = message,
                    CreatedAtUtc = whenUtc
                });
            }

            if (created.Count > 0)
            {
                dbContext.Notifications.AddRange(created);
                await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();
            }
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Failed to dispatch {EventType} notification for ticket {TicketId}.", eventType, ticketId);
        }
    }

    private static IQueryable<Ticket> ApplyVisibilityScope(IQueryable<Ticket> query, User viewer)
    {
        return viewer.RoleId switch
        {
            (int)UserRole.Admin => query,
            (int)UserRole.ReportingHead => query.Where(t => t.Department.ReportingHeadId == viewer.Id),
            (int)UserRole.SupportTeam => query.Where(t =>
                t.AssignedToUserId == viewer.Id &&
                (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired)),
            _ => query.Where(t => t.CreatedByUserId == viewer.Id)
        };
    }

    private static bool CanViewTicket(Ticket ticket, User viewer)
    {
        return viewer.RoleId switch
        {
            (int)UserRole.Admin => true,
            (int)UserRole.ReportingHead => ticket.Department?.ReportingHeadId == viewer.Id,
            (int)UserRole.SupportTeam => ticket.AssignedToUserId == viewer.Id &&
                                         ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired,
            _ => ticket.CreatedByUserId == viewer.Id
        };
    }

    private static bool CanEditTicket(Ticket ticket, User actor)
    {
        if (ticket.Status == TicketStatus.Closed || ticket.ReviewStatus == ReviewStatus.Rejected)
            return false;

        if (actor.RoleId == (int)UserRole.Admin)
            return true;

        if (actor.RoleId == (int)UserRole.SupportTeam)
            return ticket.AssignedToUserId == actor.Id;

        if (actor.RoleId == (int)UserRole.Employee)
            return ticket.CreatedByUserId == actor.Id &&
                   ticket.Status is TicketStatus.Open or TicketStatus.Reopened;

        return false;
    }

    private static bool CanManageWorkStatus(Ticket ticket, User actor)
    {
        return actor.RoleId == (int)UserRole.Admin ||
               (actor.RoleId == (int)UserRole.SupportTeam && ticket.AssignedToUserId == actor.Id);
    }

    private static bool CanReopenTicket(Ticket ticket, User actor)
    {
        return actor.RoleId == (int)UserRole.Admin ||
               (actor.RoleId == (int)UserRole.Employee && ticket.CreatedByUserId == actor.Id) ||
               (actor.RoleId == (int)UserRole.ReportingHead && ticket.Department?.ReportingHeadId == actor.Id);
    }

    private static bool CanCloseTicket(Ticket ticket, User actor)
    {
        if (actor.RoleId == (int)UserRole.Admin)
            return true;

        if (actor.RoleId == (int)UserRole.Employee && ticket.CreatedByUserId == actor.Id)
            return true;

        if (actor.RoleId == (int)UserRole.ReportingHead && ticket.Department?.ReportingHeadId == actor.Id)
            return true;

        return false;
    }

    private static bool CanReviewTicket(Ticket ticket, User actor)
    {
        return actor.RoleId == (int)UserRole.ReportingHead &&
               ticket.Department?.ReportingHeadId == actor.Id;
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
