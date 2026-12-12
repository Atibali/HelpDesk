using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class TicketService(
    IHelpDeskDbContext dbContext,
    ITicketNumberGenerator numberGenerator,
    ITicketAssignmentService? assignmentService = null) : ITicketService
{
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
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (employee is null || !employee.IsActive)
            return ServiceResult<CreateTicketResponse>.Fail("Authenticated employee was not found or is inactive.", ServiceErrorType.Forbidden);

        if (!employee.DepartmentId.HasValue || employee.Department is null)
            return ServiceResult<CreateTicketResponse>.Fail("Your account is not assigned to a department. Please contact the administrator.");

        if (!employee.Department.IsActive)
            return ServiceResult<CreateTicketResponse>.Fail("Your department is inactive. Please contact the administrator.");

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
            CreatedAtUtc = nowUtc
        });

        AddNotifications(
            ticket,
            [employee.Department.ReportingHeadId],
            employee.Id,
            NotificationEventType.TicketCreated,
            $"New ticket {ticket.TicketNumber}",
            $"{employee.FullName} raised \"{ticket.Title}\" ({ticket.Priority} priority).",
            nowUtc);

        if (assignmentService is not null)
        {
            await assignmentService.TryAssignTicketAsync(ticket, cancellationToken: cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        string? assignedToName = null;
        if (ticket.AssignedToUserId.HasValue)
        {
            assignedToName = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == ticket.AssignedToUserId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var assignmentState = ticket.AssignedToUserId.HasValue
            ? "Assigned"
            : (ticket.IsQueuedForAssignment ? "Queued" : "Unassigned");

        return ServiceResult<CreateTicketResponse>.Ok(
            new CreateTicketResponse(
                ticket.Id,
                ticket.TicketNumber,
                ticket.Title,
                ticket.Category.ToString(),
                ticket.Priority.ToString(),
                ticket.Status.ToString(),
                ticket.CreatedAtUtc,
                assignmentState,
                assignedToName),
            "Ticket created successfully.");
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
                t.ResolvedByUser != null ? t.ResolvedByUser.FullName : null))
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

        if (ticket!.Priority != request.Priority)
        {
            AddAudit(ticket, actor!, AuditActionType.PriorityChanged, "Priority",
                ticket.Priority.ToString(), request.Priority.ToString(), "Priority updated.", now);
            ticket.Priority = request.Priority;
            hasChanges = true;
            updatedFields.Add("priority");
        }

        if (ticket.Category != request.Category)
        {
            AddAudit(ticket, actor!, AuditActionType.CategoryChanged, "Category",
                ticket.Category.ToString(), request.Category.ToString(), "Category updated.", now);
            ticket.Category = request.Category;
            hasChanges = true;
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

        if (!TicketWorkflowRules.CanTransition(ticket!.Status, request.TargetStatus))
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

        if (!TicketWorkflowRules.CanTransition(ticket!.Status, TicketStatus.Resolved))
            return ServiceResult<TicketDetailDto>.Fail($"Cannot resolve a ticket in {ticket.Status} status.");

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.Resolved;
        ticket.ResolutionNotes = notes;
        ticket.ResolvedByUserId = actor!.Id;
        ticket.ResolvedAtUtc = now;
        ticket.IsQueuedForAssignment = false;
        ticket.QueuedAtUtc = null;
        if (ticket.ReviewStatus != ReviewStatus.NotRequired)
        {
            ticket.ReviewStatus = ReviewStatus.Pending;
            ticket.ReviewedByUserId = null;
            ticket.ReviewedAtUtc = null;
            ticket.ReviewRemarks = null;
        }
        ticket.UpdatedAtUtc = now;

        AddAudit(ticket, actor, AuditActionType.Resolved, "Status",
            oldStatus.ToString(), nameof(TicketStatus.Resolved), notes, now);

        var headId = await dbContext.Departments
            .AsNoTracking()
            .Where(d => d.Id == ticket.DepartmentId)
            .Select(d => d.ReportingHeadId)
            .FirstOrDefaultAsync(cancellationToken);

        AddNotifications(
            ticket,
            [ticket.CreatedByUserId, headId],
            actor.Id,
            NotificationEventType.TicketResolved,
            $"{ticket.TicketNumber} resolved",
            $"Ticket \"{ticket.Title}\" was marked Resolved by {actor.FullName} and is ready for review.",
            now);

        await dbContext.SaveChangesAsync(cancellationToken);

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
            var msg = ticket.Status == TicketStatus.Resolved
                ? "Only closed tickets can be reopened. Reject the review to return a resolved ticket to support."
                : $"Cannot reopen a ticket in {ticket.Status} status.";
            return ServiceResult<TicketDetailDto>.Fail(msg);
        }

        var now = DateTime.UtcNow;
        var oldStatus = ticket.Status;

        ticket.Status = TicketStatus.Reopened;
        ticket.ReopenedAtUtc = now;
        ticket.ReopenCount += 1;
        ticket.ClosedByUserId = null;
        ticket.ClosedAtUtc = null;
        if (ticket.ReviewStatus != ReviewStatus.NotRequired)
        {
            ticket.ReviewStatus = ReviewStatus.Pending;
            ticket.ReviewedByUserId = null;
            ticket.ReviewedAtUtc = null;
            ticket.ReviewRemarks = null;
        }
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

        if (assignmentService is not null && !await CanRetainAssigneeAsync(ticket, cancellationToken))
        {
            await assignmentService.TryAssignTicketAsync(
                ticket,
                previousAssignedUserId: ticket.AssignedToUserId,
                isReassignment: ticket.AssignedToUserId.HasValue,
                cancellationToken: cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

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
            return ServiceResult<TicketDetailDto>.Fail("Support team members cannot close tickets. Only the Reporting Head, Administrator, or ticket creator may close an approved resolved ticket.", ServiceErrorType.Forbidden);

        if (!TicketWorkflowRules.CanTransition(ticket!.Status, TicketStatus.Closed))
            return ServiceResult<TicketDetailDto>.Fail($"Cannot close a ticket in {ticket.Status} status. Tickets must be Resolved before closing.");

        if (ticket.ReviewStatus == ReviewStatus.Rejected)
            return ServiceResult<TicketDetailDto>.Fail("Rejected tickets cannot be closed. They must be re-resolved and approved first.");

        if (ticket.ReviewStatus == ReviewStatus.Pending)
            return ServiceResult<TicketDetailDto>.Fail("Ticket must be approved by a Reporting Head or Administrator before closing.");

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
            return ServiceResult<TicketDetailDto>.Fail("Review decision must be Approved or Rejected.");

        var remarks = request.Remarks?.Trim();
        if (request.Decision == ReviewStatus.Rejected && (string.IsNullOrWhiteSpace(remarks) || remarks.Length < 5))
            return ServiceResult<TicketDetailDto>.Fail("Please provide review remarks (at least 5 characters) when rejecting a ticket.");

        var (actor, ticket, error) = await LoadTicketForActionAsync(ticketId, currentUser, cancellationToken);
        if (error is not null)
            return error;

        if (!CanReviewTicket(ticket!, actor!))
            return ServiceResult<TicketDetailDto>.Fail("Only the department Reporting Head or an Administrator can review this ticket.", ServiceErrorType.Forbidden);

        if (ticket!.Status != TicketStatus.Resolved)
            return ServiceResult<TicketDetailDto>.Fail("Only resolved tickets can be reviewed. Wait until support resolves this ticket.");

        if (request.Decision == ReviewStatus.Rejected && request.CloseTicket)
            return ServiceResult<TicketDetailDto>.Fail("A rejected ticket cannot be closed.");

        if (request.CloseTicket && ticket.Status != TicketStatus.Resolved)
            return ServiceResult<TicketDetailDto>.Fail("Only resolved tickets can be closed on approval.");

        var now = DateTime.UtcNow;
        var previousReview = ticket.ReviewStatus;

        ticket.ReviewStatus = request.Decision;
        ticket.ReviewedByUserId = actor!.Id;
        ticket.ReviewedAtUtc = now;
        ticket.ReviewRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks;
        ticket.UpdatedAtUtc = now;

        var auditNote = string.IsNullOrWhiteSpace(remarks)
            ? $"Ticket marked as {request.Decision} by {actor.FullName}."
            : remarks;

        AddAudit(ticket, actor, AuditActionType.Reviewed, "ReviewStatus",
            previousReview.ToString(), request.Decision.ToString(), auditNote, now);

        var freedCapacity = false;

        if (request.Decision == ReviewStatus.Rejected && ticket.Status == TicketStatus.Resolved)
        {
            ticket.Status = TicketStatus.Reopened;
            ticket.ReopenedAtUtc = now;
            ticket.ReopenCount += 1;
            ticket.ClosedByUserId = null;
            ticket.ClosedAtUtc = null;

            dbContext.TicketComments.Add(new TicketComment
            {
                TicketId = ticket.Id,
                AuthorUserId = actor.Id,
                CommentText = $"Review Rejected: {remarks}",
                IsInternalNote = false,
                CreatedAtUtc = now
            });

            AddAudit(ticket, actor, AuditActionType.Reopened, "Status",
                nameof(TicketStatus.Resolved), nameof(TicketStatus.Reopened),
                $"Returned to support after review rejection: {remarks}", now);

            if (assignmentService is not null && !await CanRetainAssigneeAsync(ticket, cancellationToken))
            {
                await assignmentService.TryAssignTicketAsync(
                    ticket,
                    previousAssignedUserId: ticket.AssignedToUserId,
                    isReassignment: ticket.AssignedToUserId.HasValue,
                    cancellationToken: cancellationToken);
            }
        }
        else if (request.Decision == ReviewStatus.Approved && request.CloseTicket)
        {
            ticket.Status = TicketStatus.Closed;
            ticket.ClosedByUserId = actor.Id;
            ticket.ClosedAtUtc = now;
            ticket.IsQueuedForAssignment = false;
            ticket.QueuedAtUtc = null;
            freedCapacity = ticket.AssignedToUserId.HasValue;

            AddAudit(ticket, actor, AuditActionType.Closed, "Status",
                nameof(TicketStatus.Resolved), nameof(TicketStatus.Closed),
                string.IsNullOrWhiteSpace(remarks) ? "Approved and closed by reviewer." : remarks, now);
        }

        var reviewBody = request.Decision == ReviewStatus.Rejected
            ? $"Review rejected for \"{ticket.Title}\": {remarks}"
            : (request.CloseTicket
                ? $"Ticket \"{ticket.Title}\" was approved and closed by {actor.FullName}."
                : $"Ticket \"{ticket.Title}\" was approved by {actor.FullName} and is ready to close.");

        AddNotifications(
            ticket,
            [ticket.CreatedByUserId, ticket.AssignedToUserId],
            actor.Id,
            NotificationEventType.TicketReviewed,
            $"{ticket.TicketNumber} review {request.Decision.ToString().ToLowerInvariant()}",
            reviewBody,
            now);

        await dbContext.SaveChangesAsync(cancellationToken);

        if (freedCapacity && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var message = request.Decision == ReviewStatus.Rejected
            ? "Ticket review rejected and returned to support."
            : (request.CloseTicket ? "Ticket approved and closed." : "Ticket approved.");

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

        var ticket = await dbContext.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null)
            return ServiceResult<TicketCommentDto>.Fail("Ticket not found.", ServiceErrorType.NotFound);

        if (!CanViewTicket(ticket, actor))
            return ServiceResult<TicketCommentDto>.Fail("You do not have permission to comment on this ticket.", ServiceErrorType.Forbidden);

        if (ticket.Status == TicketStatus.Closed)
            return ServiceResult<TicketCommentDto>.Fail("Comments cannot be added to a closed ticket.");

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

        var ticket = await dbContext.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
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
                t.Status != TicketStatus.Resolved &&
                t.Status != TicketStatus.Closed &&
                ((int)t.Priority > (int)ticket.Priority ||
                 ((int)t.Priority == (int)ticket.Priority &&
                  ((t.QueuedAtUtc ?? t.CreatedAtUtc) < ticketTime ||
                   ((t.QueuedAtUtc ?? t.CreatedAtUtc) == ticketTime && t.Id < ticket.Id)))),
                cancellationToken);

        return aheadCount + 1;
    }

    private async Task<bool> CanRetainAssigneeAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        if (!ticket.AssignedToUserId.HasValue)
            return false;

        var assignee = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.SupportProfile)
            .FirstOrDefaultAsync(u => u.Id == ticket.AssignedToUserId.Value, cancellationToken);

        if (assignee is null || !assignee.IsActive || assignee.RoleId != (int)UserRole.SupportTeam)
            return false;

        var isAvailable = assignee.SupportProfile?.IsAvailable ?? true;
        var isEligible = assignee.SupportProfile?.IsEligibleForAutoAssign ?? true;
        if (!isAvailable || !isEligible)
            return false;

        var maxCap = assignee.SupportProfile?.MaxActiveTickets ?? 3;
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
            .Include(t => t.CreatedByUser)
            .Include(t => t.AssignedToUser)
            .Include(t => t.ResolvedByUser)
            .Include(t => t.ClosedByUser)
            .Include(t => t.ReviewedByUser)
            .Include(t => t.Attachments).ThenInclude(a => a.UploadedByUser)
            .Include(t => t.Comments).ThenInclude(c => c.AuthorUser).ThenInclude(u => u.Role)
            .Include(t => t.AssignmentLogs).ThenInclude(l => l.AssignedToUser)
            .Include(t => t.AssignmentLogs).ThenInclude(l => l.PreviousAssignedToUser)
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
    }

    private static TicketDetailDto MapToDetailDto(Ticket ticket, User viewer, int? queuePosition = null)
    {
        var isEmployee = viewer.RoleId == (int)UserRole.Employee;
        var isNotClosed = ticket.Status != TicketStatus.Closed;

        var canUploadAttachments = isNotClosed && (
            viewer.RoleId == (int)UserRole.Admin ||
            (isEmployee && ticket.CreatedByUserId == viewer.Id) ||
            (viewer.RoleId == (int)UserRole.SupportTeam && ticket.AssignedToUserId == viewer.Id));

        var canDeleteAttachments = isNotClosed && (
            viewer.RoleId == (int)UserRole.Admin ||
            ticket.Attachments.Any(a => a.UploadedByUserId == viewer.Id));

        var actions = new TicketAvailableActionsDto(
            CanUpdateDetails: CanEditTicket(ticket, viewer),
            CanStartWork: CanManageWorkStatus(ticket, viewer) && TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.InProgress),
            CanResolve: CanManageWorkStatus(ticket, viewer) && TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Resolved),
            CanReopen: CanReopenTicket(ticket, viewer) && TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Reopened),
            CanClose: CanCloseTicket(ticket, viewer) &&
                      TicketWorkflowRules.CanTransition(ticket.Status, TicketStatus.Closed) &&
                      ticket.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired,
            CanComment: isNotClosed && CanViewTicket(ticket, viewer),
            CanPostInternalNote: isNotClosed && viewer.RoleId != (int)UserRole.Employee,
            CanReview: ticket.Status == TicketStatus.Resolved && CanReviewTicket(ticket, viewer));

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
            assignmentLogs);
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

    private static bool CanEditTicket(Ticket ticket, User actor)
    {
        if (ticket.Status == TicketStatus.Closed)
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
               (actor.RoleId == (int)UserRole.ReportingHead && actor.DepartmentId == ticket.DepartmentId);
    }

    private static bool CanCloseTicket(Ticket ticket, User actor)
    {
        if (actor.RoleId == (int)UserRole.Admin)
            return true;

        if (actor.RoleId == (int)UserRole.Employee && ticket.CreatedByUserId == actor.Id)
            return true;

        if (actor.RoleId == (int)UserRole.ReportingHead && actor.DepartmentId == ticket.DepartmentId)
            return true;

        return false;
    }

    private static bool CanReviewTicket(Ticket ticket, User actor)
    {
        return actor.RoleId == (int)UserRole.Admin ||
               (actor.RoleId == (int)UserRole.ReportingHead &&
                actor.DepartmentId.HasValue &&
                actor.DepartmentId.Value == ticket.DepartmentId);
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
