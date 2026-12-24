using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.ReportingHead;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.ReportingHead;

public sealed class ReportingHeadService(IHelpDeskDbContext dbContext, IAppCache? appCache = null) : IReportingHeadService
{
    public async Task<ServiceResult<ReportingHeadDashboardDto>> GetDashboardAsync(
        CurrentUserContext currentUser,
        int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var key = $"{currentUser.UserId}:{currentUser.Role}:{currentUser.DepartmentId}:{departmentId?.ToString() ?? "default"}";
        if (appCache is not null)
            return await appCache.GetOrCreateAsync("dashboards.reporting", key, TimeSpan.FromMinutes(3),
                () => LoadDashboardAsync(currentUser, departmentId, cancellationToken));
        return await LoadDashboardAsync(currentUser, departmentId, cancellationToken);
    }

    private async Task<ServiceResult<ReportingHeadDashboardDto>> LoadDashboardAsync(CurrentUserContext currentUser, int? departmentId, CancellationToken cancellationToken)
    {
        var (actor, department, error) = await ResolveTargetDepartmentAsync(currentUser, departmentId, cancellationToken);
        if (error is not null)
            return ServiceResult<ReportingHeadDashboardDto>.Fail(error.Message, error.ErrorType);

        var deptId = department!.Id;
        var allTickets = await LoadDepartmentTicketsAsync(department, actor!, cancellationToken);

        var teamUsers = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Where(u => u.DepartmentId == deptId)
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var ticketStatsByCreator = allTickets
            .GroupBy(t => t.CreatedByUserId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Submitted: g.Count(),
                    Active: g.Count(t =>
                        t.ReviewStatus != nameof(ReviewStatus.Rejected) &&
                        t.Status is not (nameof(TicketStatus.Resolved) or nameof(TicketStatus.Closed)))
                ));

        var teamMembers = teamUsers
            .Select(u =>
            {
                var stats = ticketStatsByCreator.GetValueOrDefault(u.Id);
                return new ReportingHeadTeamMemberDto(
                    UserId: u.Id,
                    EmployeeCode: u.EmployeeCode,
                    FullName: u.FullName,
                    Email: u.Email,
                    RoleName: u.Role.Name,
                    IsActive: u.IsActive,
                    SubmittedTicketCount: stats.Submitted,
                    ActiveTicketCount: stats.Active);
            })
            .ToList();

        var summary = new ReportingHeadSummaryDto(
            DepartmentId: department.Id,
            DepartmentCode: department.Code,
            DepartmentName: department.Name,
            TotalTickets: allTickets.Count,
            PendingReviewCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Pending) && t.Status == nameof(TicketStatus.Open)),
            ApprovedCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Approved)),
            RejectedCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Rejected)),
            OpenOrAssignedCount: allTickets.Count(t => t.ReviewStatus != nameof(ReviewStatus.Rejected) && t.Status is nameof(TicketStatus.Open) or nameof(TicketStatus.Assigned)),
            InProgressCount: allTickets.Count(t => t.Status == nameof(TicketStatus.InProgress)),
            ResolvedCount: allTickets.Count(t => t.Status == nameof(TicketStatus.Resolved)),
            ClosedCount: allTickets.Count(t => t.Status == nameof(TicketStatus.Closed)),
            ReopenedCount: allTickets.Count(t => t.Status == nameof(TicketStatus.Reopened)),
            TeamMemberCount: teamMembers.Count);

        return ServiceResult<ReportingHeadDashboardDto>.Ok(
            new ReportingHeadDashboardDto(summary, teamMembers, allTickets));
    }

    public async Task<ServiceResult<PagedResult<ReportingHeadTicketDto>>> GetDepartmentTicketsAsync(
        CurrentUserContext currentUser,
        ReviewStatus? reviewStatus = null,
        TicketStatus? status = null,
        string? search = null,
        int? departmentId = null,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var (actor, department, error) = await ResolveTargetDepartmentAsync(currentUser, departmentId, cancellationToken);
        if (error is not null)
            return ServiceResult<PagedResult<ReportingHeadTicketDto>>.Fail(error.Message, error.ErrorType);

        page = page < 1 ? 1 : page;
        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;

        var query = BuildDepartmentTicketsQuery(department!.Id, reviewStatus, status, search);
        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);

        var rows = await query
            .OrderBy(t => t.ReviewStatus == ReviewStatus.Pending && t.Status == TicketStatus.Open ? 0 : 1)
            .ThenBy(t => t.Status == TicketStatus.Closed || t.ReviewStatus == ReviewStatus.Rejected ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new DepartmentTicketRow(
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                t.ReviewStatus,
                t.CreatedByUserId,
                t.CreatedByUser.FullName,
                t.AssignedToUser != null ? t.AssignedToUser.FullName : null,
                t.ResolvedByUser != null ? t.ResolvedByUser.FullName : null,
                t.Attachments.Count,
                t.Comments.Count,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.ReviewedByUserId,
                t.ReviewedByUser != null ? t.ReviewedByUser.FullName : null,
                t.ReviewedAtUtc,
                t.ReviewRemarks,
                t.IsQueuedForAssignment,
                t.AssignedToUserId,
                t.AssignedToUser != null && t.AssignedToUser.Department != null ? t.AssignedToUser.Department.Name : null,
                t.AssignedToUser != null ? t.AssignedToUser.DepartmentId : null))
            .ToListAsync(cancellationToken);

        var items = MapDepartmentTicketRows(rows, department, actor!);
        return ServiceResult<PagedResult<ReportingHeadTicketDto>>.Ok(
            new PagedResult<ReportingHeadTicketDto>(items, totalCount, page, pageSize));
    }

    private async Task<(User? Actor, Department? Department, ServiceResult<object>? Error)> ResolveTargetDepartmentAsync(
        CurrentUserContext currentUser,
        int? requestedDepartmentId,
        CancellationToken cancellationToken)
    {
        var actor = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (actor is null || !actor.IsActive)
            return (null, null, ServiceResult<object>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden));

        if (actor.RoleId != (int)UserRole.ReportingHead && actor.RoleId != (int)UserRole.Admin)
            return (actor, null, ServiceResult<object>.Fail("Only Reporting Heads or Administrators can access department review views.", ServiceErrorType.Forbidden));

        Department? department;
        if (actor.RoleId == (int)UserRole.ReportingHead)
        {
            if (requestedDepartmentId.HasValue)
            {
                department = await dbContext.Departments
                    .AsNoTracking()
                    .Include(d => d.ReportingHead)
                    .FirstOrDefaultAsync(d => d.Id == requestedDepartmentId.Value, cancellationToken);

                if (department is null)
                    return (actor, null, ServiceResult<object>.Fail("Department not found.", ServiceErrorType.NotFound));

                if (department.ReportingHeadId != actor.Id)
                    return (actor, null, ServiceResult<object>.Fail("You can only view tickets and members in departments where you are the assigned Reporting Head.", ServiceErrorType.Forbidden));

                return (actor, department, null);
            }

            department = await dbContext.Departments
                .AsNoTracking()
                .Include(d => d.ReportingHead)
                .Where(d => d.ReportingHeadId == actor.Id)
                .OrderByDescending(d => d.IsActive)
                .ThenByDescending(d => actor.DepartmentId.HasValue && d.Id == actor.DepartmentId.Value)
                .ThenBy(d => d.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (department is null)
                return (actor, null, ServiceResult<object>.Fail("Your Reporting Head account is not assigned as the Reporting Head of any department.", ServiceErrorType.Forbidden));

            return (actor, department, null);
        }

        int targetDeptId;
        if (requestedDepartmentId.HasValue)
        {
            targetDeptId = requestedDepartmentId.Value;
        }
        else if (actor.DepartmentId.HasValue)
        {
            targetDeptId = actor.DepartmentId.Value;
        }
        else
        {
            var firstDept = await dbContext.Departments.AsNoTracking()
                .Where(d => d.IsActive)
                .OrderBy(d => d.Id)
                .Select(d => (int?)d.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (!firstDept.HasValue)
                return (actor, null, ServiceResult<object>.Fail("No active department found.", ServiceErrorType.NotFound));

            targetDeptId = firstDept.Value;
        }

        department = await dbContext.Departments
            .AsNoTracking()
            .Include(d => d.ReportingHead)
            .FirstOrDefaultAsync(d => d.Id == targetDeptId, cancellationToken);

        if (department is null)
            return (actor, null, ServiceResult<object>.Fail("Department not found.", ServiceErrorType.NotFound));

        return (actor, department, null);
    }

    private IQueryable<Ticket> BuildDepartmentTicketsQuery(
        int departmentId,
        ReviewStatus? reviewStatus = null,
        TicketStatus? status = null,
        string? search = null)
    {
        var query = dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.DepartmentId == departmentId);

        if (reviewStatus.HasValue)
            query = query.Where(t => t.ReviewStatus == reviewStatus.Value);

        if (status.HasValue)
            query = query.Where(t => t.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(t =>
                t.TicketNumber.ToLower().Contains(term) ||
                t.Title.ToLower().Contains(term) ||
                t.CreatedByUser.FullName.ToLower().Contains(term));
        }

        return query;
    }

    private async Task<IReadOnlyList<ReportingHeadTicketDto>> LoadDepartmentTicketsAsync(
        Department department,
        User actor,
        CancellationToken cancellationToken,
        ReviewStatus? reviewStatus = null,
        TicketStatus? status = null,
        string? search = null)
    {
        var rows = await BuildDepartmentTicketsQuery(department.Id, reviewStatus, status, search)
            .OrderBy(t => t.ReviewStatus == ReviewStatus.Pending && t.Status == TicketStatus.Open ? 0 : 1)
            .ThenBy(t => t.Status == TicketStatus.Closed || t.ReviewStatus == ReviewStatus.Rejected ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
            .Select(t => new DepartmentTicketRow(
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                t.ReviewStatus,
                t.CreatedByUserId,
                t.CreatedByUser.FullName,
                t.AssignedToUser != null ? t.AssignedToUser.FullName : null,
                t.ResolvedByUser != null ? t.ResolvedByUser.FullName : null,
                t.Attachments.Count,
                t.Comments.Count,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.ReviewedByUserId,
                t.ReviewedByUser != null ? t.ReviewedByUser.FullName : null,
                t.ReviewedAtUtc,
                t.ReviewRemarks,
                t.IsQueuedForAssignment,
                t.AssignedToUserId,
                t.AssignedToUser != null && t.AssignedToUser.Department != null ? t.AssignedToUser.Department.Name : null,
                t.AssignedToUser != null ? t.AssignedToUser.DepartmentId : null))
            .ToListAsync(cancellationToken);

        return MapDepartmentTicketRows(rows, department, actor);
    }

    private static IReadOnlyList<ReportingHeadTicketDto> MapDepartmentTicketRows(
        IEnumerable<DepartmentTicketRow> rows,
        Department department,
        User actor)
    {
        var isAssignedHead = actor.RoleId == (int)UserRole.ReportingHead &&
                             department.ReportingHeadId == actor.Id;
        var hasActiveHead = department.ReportingHead is not null &&
                            department.ReportingHead.IsActive &&
                            department.ReportingHead.RoleId == (int)UserRole.ReportingHead;

        return rows
            .Select(t => new ReportingHeadTicketDto(
                Id: t.Id,
                TicketNumber: t.TicketNumber,
                Title: t.Title,
                Category: t.Category.ToString(),
                Priority: t.Priority.ToString(),
                Status: t.Status.ToString(),
                ReviewStatus: t.ReviewStatus.ToString(),
                CreatedByUserId: t.CreatedByUserId,
                CreatedByName: t.CreatedByName,
                AssignedToName: t.AssignedToName,
                ResolvedByName: t.ResolvedByName,
                AttachmentCount: t.AttachmentCount,
                CommentCount: t.CommentCount,
                CreatedAtUtc: t.CreatedAtUtc,
                UpdatedAtUtc: t.UpdatedAtUtc,
                ReviewedByName: t.ReviewedByName,
                ReviewedAtUtc: t.ReviewedAtUtc,
                ReviewRemarks: t.ReviewRemarks,
                CanReview: isAssignedHead &&
                           t.ReviewStatus == ReviewStatus.Pending &&
                           t.Status == TicketStatus.Open,
                CanClose: t.Status == TicketStatus.Resolved &&
                          t.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired,
                ReviewedByUserId: t.ReviewedByUserId,
                RequiresReportingHeadResolution: t.ReviewStatus == ReviewStatus.Pending && !hasActiveHead,
                IsQueuedForAssignment: t.IsQueuedForAssignment,
                AssignmentState: t.AssignedToUserId.HasValue ? "Assigned" : (t.IsQueuedForAssignment ? "Queued" : "Unassigned"),
                AssignedToDepartmentName: t.AssignedToDepartmentName,
                IsCrossDepartmentAssigned: t.AssignedToUserId.HasValue && t.AssignedToDepartmentId.HasValue && t.AssignedToDepartmentId.Value != department.Id))
            .ToList();
    }

    private sealed record DepartmentTicketRow(
        int Id,
        string TicketNumber,
        string Title,
        TicketCategory Category,
        TicketPriority Priority,
        TicketStatus Status,
        ReviewStatus ReviewStatus,
        int CreatedByUserId,
        string CreatedByName,
        string? AssignedToName,
        string? ResolvedByName,
        int AttachmentCount,
        int CommentCount,
        DateTime CreatedAtUtc,
        DateTime? UpdatedAtUtc,
        int? ReviewedByUserId,
        string? ReviewedByName,
        DateTime? ReviewedAtUtc,
        string? ReviewRemarks,
        bool IsQueuedForAssignment,
        int? AssignedToUserId,
        string? AssignedToDepartmentName,
        int? AssignedToDepartmentId);
}
