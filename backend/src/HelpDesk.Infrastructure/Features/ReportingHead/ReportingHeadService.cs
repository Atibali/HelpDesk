using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.ReportingHead;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.ReportingHead;

public sealed class ReportingHeadService(IHelpDeskDbContext dbContext) : IReportingHeadService
{
    public async Task<ServiceResult<ReportingHeadDashboardDto>> GetDashboardAsync(
        CurrentUserContext currentUser,
        int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var (department, error) = await ResolveTargetDepartmentAsync(currentUser, departmentId, cancellationToken);
        if (error is not null)
            return ServiceResult<ReportingHeadDashboardDto>.Fail(error.Message, error.ErrorType);

        var deptId = department!.Id;
        var allTickets = await LoadDepartmentTicketsAsync(deptId, cancellationToken);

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
                    Active: g.Count(t => t.Status is not (nameof(TicketStatus.Resolved) or nameof(TicketStatus.Closed)))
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
            PendingReviewCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Pending) && t.Status == nameof(TicketStatus.Resolved)),
            ApprovedCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Approved)),
            RejectedCount: allTickets.Count(t => t.ReviewStatus == nameof(ReviewStatus.Rejected)),
            OpenOrAssignedCount: allTickets.Count(t => t.Status is nameof(TicketStatus.Open) or nameof(TicketStatus.Assigned)),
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
        var (department, error) = await ResolveTargetDepartmentAsync(currentUser, departmentId, cancellationToken);
        if (error is not null)
            return ServiceResult<PagedResult<ReportingHeadTicketDto>>.Fail(error.Message, error.ErrorType);

        var tickets = await LoadDepartmentTicketsAsync(department!.Id, cancellationToken, reviewStatus, status, search);
        page = page < 1 ? 1 : page;
        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;
        var totalCount = tickets.Count;
        var items = tickets.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return ServiceResult<PagedResult<ReportingHeadTicketDto>>.Ok(
            new PagedResult<ReportingHeadTicketDto>(items, totalCount, page, pageSize));
    }

    private async Task<(Department? Department, ServiceResult<object>? Error)> ResolveTargetDepartmentAsync(
        CurrentUserContext currentUser,
        int? requestedDepartmentId,
        CancellationToken cancellationToken)
    {
        var actor = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, cancellationToken);

        if (actor is null || !actor.IsActive)
            return (null, ServiceResult<object>.Fail("Authenticated user account is inactive or not found.", ServiceErrorType.Forbidden));

        if (actor.RoleId != (int)UserRole.ReportingHead && actor.RoleId != (int)UserRole.Admin)
            return (null, ServiceResult<object>.Fail("Only Reporting Heads or Administrators can access department review views.", ServiceErrorType.Forbidden));

        int targetDeptId;
        if (actor.RoleId == (int)UserRole.ReportingHead)
        {
            if (!actor.DepartmentId.HasValue)
                return (null, ServiceResult<object>.Fail("Your Reporting Head account is not assigned to a department.", ServiceErrorType.Forbidden));

            if (requestedDepartmentId.HasValue && requestedDepartmentId.Value != actor.DepartmentId.Value)
                return (null, ServiceResult<object>.Fail("You can only view tickets and members in your own department.", ServiceErrorType.Forbidden));

            targetDeptId = actor.DepartmentId.Value;
        }
        else
        {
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
                    return (null, ServiceResult<object>.Fail("No active department found.", ServiceErrorType.NotFound));

                targetDeptId = firstDept.Value;
            }
        }

        var department = await dbContext.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == targetDeptId, cancellationToken);

        if (department is null)
            return (null, ServiceResult<object>.Fail("Department not found.", ServiceErrorType.NotFound));

        return (department, null);
    }

    private async Task<IReadOnlyList<ReportingHeadTicketDto>> LoadDepartmentTicketsAsync(
        int departmentId,
        CancellationToken cancellationToken,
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

        var rows = await query
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                t.ReviewStatus,
                t.CreatedByUserId,
                CreatedByName = t.CreatedByUser.FullName,
                AssignedToName = t.AssignedToUser != null ? t.AssignedToUser.FullName : null,
                ResolvedByName = t.ResolvedByUser != null ? t.ResolvedByUser.FullName : null,
                AttachmentCount = t.Attachments.Count,
                CommentCount = t.Comments.Count,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                ReviewedByName = t.ReviewedByUser != null ? t.ReviewedByUser.FullName : null,
                t.ReviewedAtUtc,
                t.ReviewRemarks
            })
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(t => t.ReviewStatus == ReviewStatus.Pending && t.Status == TicketStatus.Resolved ? 0 : 1)
            .ThenBy(t => t.Status == TicketStatus.Closed ? 1 : 0)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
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
                CanReview: t.Status == TicketStatus.Resolved,
                CanClose: t.Status == TicketStatus.Resolved &&
                          t.ReviewStatus is ReviewStatus.Approved or ReviewStatus.NotRequired))
            .ToList();
    }
}
