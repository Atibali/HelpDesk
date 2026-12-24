using System.Text.RegularExpressions;
using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Admin;
using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Admin;

public sealed partial class AdminService(
    IHelpDeskDbContext dbContext,
    ISupportEligibilityService supportService,
    ITicketAssignmentService assignmentService,
    IAppCache? appCache = null) : IAdminService
{
    public async Task<ServiceResult<AdminDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken = default)
        => appCache is null
            ? await LoadDashboardAsync(cancellationToken)
            : await appCache.GetOrCreateAsync("dashboards.admin", "global", TimeSpan.FromMinutes(3), () => LoadDashboardAsync(cancellationToken));

    private async Task<ServiceResult<AdminDashboardDto>> LoadDashboardAsync(CancellationToken cancellationToken)
    {
        var ticketAggregates = await dbContext.Tickets
            .AsNoTracking()
            .GroupBy(t => new
            {
                t.DepartmentId,
                t.Status,
                t.Priority,
                t.ReviewStatus,
                t.IsQueuedForAssignment
            })
            .Select(g => new
            {
                g.Key.DepartmentId,
                g.Key.Status,
                g.Key.Priority,
                g.Key.ReviewStatus,
                g.Key.IsQueuedForAssignment,
                Count = g.Count()
            })
            .ToListAsync(cancellationToken);

        var departments = await dbContext.Departments
            .AsNoTracking()
            .Include(d => d.ReportingHead)
            .OrderBy(d => d.Name)
            .ToListAsync(cancellationToken);

        var activeHeadDeptIds = departments
            .Where(d => d.ReportingHead is not null &&
                        d.ReportingHead.IsActive &&
                        d.ReportingHead.RoleId == (int)UserRole.ReportingHead)
            .Select(d => d.Id)
            .ToHashSet();

        var ticketStats = new AdminTicketStatsDto(
            TotalTickets: ticketAggregates.Sum(t => t.Count),
            OpenCount: ticketAggregates.Where(t => t.Status == TicketStatus.Open).Sum(t => t.Count),
            AssignedCount: ticketAggregates.Where(t => t.Status == TicketStatus.Assigned).Sum(t => t.Count),
            InProgressCount: ticketAggregates.Where(t => t.Status == TicketStatus.InProgress).Sum(t => t.Count),
            ResolvedCount: ticketAggregates.Where(t => t.Status == TicketStatus.Resolved).Sum(t => t.Count),
            ClosedCount: ticketAggregates.Where(t => t.Status == TicketStatus.Closed).Sum(t => t.Count),
            ReopenedCount: ticketAggregates.Where(t => t.Status == TicketStatus.Reopened).Sum(t => t.Count),
            QueuedCount: ticketAggregates.Where(t => t.IsQueuedForAssignment && t.Status != TicketStatus.Closed).Sum(t => t.Count),
            PendingReviewCount: ticketAggregates.Where(t => t.ReviewStatus == ReviewStatus.Pending && t.Status == TicketStatus.Open).Sum(t => t.Count),
            ApprovedCount: ticketAggregates.Where(t => t.ReviewStatus == ReviewStatus.Approved).Sum(t => t.Count),
            RejectedCount: ticketAggregates.Where(t => t.ReviewStatus == ReviewStatus.Rejected).Sum(t => t.Count),
            CriticalActiveCount: ticketAggregates.Where(t => t.Priority == TicketPriority.Critical && t.ReviewStatus != ReviewStatus.Rejected && t.Status is not (TicketStatus.Resolved or TicketStatus.Closed)).Sum(t => t.Count),
            HighActiveCount: ticketAggregates.Where(t => t.Priority == TicketPriority.High && t.ReviewStatus != ReviewStatus.Rejected && t.Status is not (TicketStatus.Resolved or TicketStatus.Closed)).Sum(t => t.Count),
            UnassignedHeadPendingCount: ticketAggregates.Where(t =>
                t.ReviewStatus == ReviewStatus.Pending &&
                t.Status == TicketStatus.Open &&
                !activeHeadDeptIds.Contains(t.DepartmentId)).Sum(t => t.Count));

        var userAggregates = await dbContext.Users
            .AsNoTracking()
            .GroupBy(u => new { u.DepartmentId, u.RoleId, u.IsActive })
            .Select(g => new { g.Key.DepartmentId, g.Key.RoleId, g.Key.IsActive, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var userStats = new AdminUserStatsDto(
            TotalUsers: userAggregates.Sum(u => u.Count),
            ActiveUsers: userAggregates.Where(u => u.IsActive).Sum(u => u.Count),
            EmployeeCount: userAggregates.Where(u => u.RoleId == (int)UserRole.Employee).Sum(u => u.Count),
            SupportTeamCount: userAggregates.Where(u => u.RoleId == (int)UserRole.SupportTeam).Sum(u => u.Count),
            ReportingHeadCount: userAggregates.Where(u => u.RoleId == (int)UserRole.ReportingHead).Sum(u => u.Count),
            AdminCount: userAggregates.Where(u => u.RoleId == (int)UserRole.Admin).Sum(u => u.Count),
            ActiveDepartments: departments.Count(d => d.IsActive));

        var deptSummaries = departments.Select(d =>
        {
            var deptTickets = ticketAggregates.Where(t => t.DepartmentId == d.Id).ToList();
            return new DepartmentTicketSummaryDto(
                DepartmentId: d.Id,
                DepartmentCode: d.Code,
                DepartmentName: d.Name,
                ReportingHeadName: d.ReportingHead?.FullName,
                MemberCount: userAggregates.Where(u => u.DepartmentId == d.Id && u.IsActive).Sum(u => u.Count),
                TotalTickets: deptTickets.Sum(t => t.Count),
                ActiveTickets: deptTickets.Where(t => t.ReviewStatus != ReviewStatus.Rejected && t.Status is not (TicketStatus.Resolved or TicketStatus.Closed)).Sum(t => t.Count),
                PendingReviewTickets: deptTickets.Where(t => t.ReviewStatus == ReviewStatus.Pending && t.Status == TicketStatus.Open).Sum(t => t.Count),
                ClosedTickets: deptTickets.Where(t => t.Status == TicketStatus.Closed).Sum(t => t.Count),
                HasActiveReportingHead: activeHeadDeptIds.Contains(d.Id));
        }).ToList();

        var supportOverview = await supportService.GetOverviewAsync(cancellationToken);
        var queueOverview = await assignmentService.GetQueueOverviewAsync(cancellationToken: cancellationToken);
        var config = await ReadConfigAsync(cancellationToken);

        return ServiceResult<AdminDashboardDto>.Ok(new AdminDashboardDto(
            Tickets: ticketStats,
            Users: userStats,
            Capacity: supportOverview.Data!.Summary,
            Queue: queueOverview.Data!,
            Departments: deptSummaries,
            SupportMembers: supportOverview.Data.Members,
            Settings: config));
    }

    public async Task<ServiceResult<SystemConfigDto>> GetSystemConfigAsync(CancellationToken cancellationToken = default)
    {
        var config = await ReadConfigAsync(cancellationToken);
        return ServiceResult<SystemConfigDto>.Ok(config);
    }

    public async Task<ServiceResult<SystemConfigDto>> UpdateSystemConfigAsync(
        UpdateSystemConfigRequest request,
        int adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (request.DefaultSupportCapacity is < 1 or > 50)
            return ServiceResult<SystemConfigDto>.Fail("Default support capacity must be between 1 and 50.");

        if (request.MaxAttachmentSizeBytes is < 1_048_576 or > 52_428_800)
            return ServiceResult<SystemConfigDto>.Fail("Max attachment size must be between 1 MB and 50 MB.");

        var normalizedExts = NormalizeExtensions(request.AllowedAttachmentExtensions);
        if (normalizedExts is null)
            return ServiceResult<SystemConfigDto>.Fail("Provide at least one valid comma-separated extension (e.g., .pdf,.png,.log).");

        var prefix = request.TicketNumberPrefix?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!PrefixRegex().IsMatch(prefix))
            return ServiceResult<SystemConfigDto>.Fail("Ticket prefix must be 2–12 alphanumeric characters or hyphens.");

        await UpsertSettingAsync(
            SystemSettingKeys.DefaultSupportCapacity,
            request.DefaultSupportCapacity.ToString(),
            "Default maximum concurrent active tickets assigned to each support member.",
            adminUserId,
            cancellationToken);

        await UpsertSettingAsync(
            SystemSettingKeys.AutoAssignmentEnabled,
            request.AutoAssignmentEnabled ? "true" : "false",
            "Enables automatic ticket assignment based on availability, capacity, and priority.",
            adminUserId,
            cancellationToken);

        await UpsertSettingAsync(
            SystemSettingKeys.MaxAttachmentSizeBytes,
            request.MaxAttachmentSizeBytes.ToString(),
            "Maximum allowed attachment file size in bytes.",
            adminUserId,
            cancellationToken);

        await UpsertSettingAsync(
            SystemSettingKeys.AllowedAttachmentExtensions,
            normalizedExts,
            "Comma-separated list of permitted attachment file extensions.",
            adminUserId,
            cancellationToken);

        await UpsertSettingAsync(
            SystemSettingKeys.TicketNumberPrefix,
            prefix,
            "Prefix used when generating human-readable ticket numbers.",
            adminUserId,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("dashboards.admin", "support.overview", "support.dashboard", "support.queue");

        if (request.AutoAssignmentEnabled)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var updated = await ReadConfigAsync(cancellationToken);
        return ServiceResult<SystemConfigDto>.Ok(updated, "System configuration updated.");
    }

    private async Task<SystemConfigDto> ReadConfigAsync(CancellationToken cancellationToken)
    {
        var all = await dbContext.SystemSettings
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var map = all.ToDictionary(s => s.SettingKey, s => s.SettingValue);

        var capacity = map.TryGetValue(SystemSettingKeys.DefaultSupportCapacity, out var rawCap) &&
                       int.TryParse(rawCap, out var cap) && cap >= 1
            ? cap
            : 3;

        var autoAssign = !map.TryGetValue(SystemSettingKeys.AutoAssignmentEnabled, out var rawAuto) ||
                         !bool.TryParse(rawAuto, out var parsedAuto) ||
                         parsedAuto;

        var maxSize = map.TryGetValue(SystemSettingKeys.MaxAttachmentSizeBytes, out var rawSize) &&
                      long.TryParse(rawSize, out var size) && size > 0
            ? size
            : 10 * 1024 * 1024L;

        var extensions = map.TryGetValue(SystemSettingKeys.AllowedAttachmentExtensions, out var rawExts) &&
                         !string.IsNullOrWhiteSpace(rawExts)
            ? rawExts
            : ".pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx";

        var prefix = map.TryGetValue(SystemSettingKeys.TicketNumberPrefix, out var rawPrefix) &&
                     !string.IsNullOrWhiteSpace(rawPrefix)
            ? rawPrefix
            : "TKT";

        var lastUpdated = all.Count > 0 ? all.Max(s => s.UpdatedAtUtc) : (DateTime?)null;

        return new SystemConfigDto(capacity, autoAssign, maxSize, extensions, prefix, lastUpdated);
    }

    private async Task UpsertSettingAsync(
        string key,
        string value,
        string description,
        int adminUserId,
        CancellationToken cancellationToken)
    {
        var existing = await dbContext.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == key, cancellationToken);
        var now = DateTime.UtcNow;

        if (existing is null)
        {
            dbContext.SystemSettings.Add(new SystemSetting
            {
                SettingKey = key,
                SettingValue = value,
                Description = description,
                UpdatedByUserId = adminUserId,
                UpdatedAtUtc = now
            });
        }
        else
        {
            existing.SettingValue = value;
            existing.UpdatedByUserId = adminUserId;
            existing.UpdatedAtUtc = now;
        }
    }

    private static string? NormalizeExtensions(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var items = raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : $".{e.ToLowerInvariant()}")
            .Distinct()
            .ToList();

        if (items.Count == 0 || items.Any(e => !ExtensionRegex().IsMatch(e)))
            return null;

        return string.Join(',', items);
    }

    [GeneratedRegex(@"^\.[a-z0-9]{1,10}$")]
    private static partial Regex ExtensionRegex();

    [GeneratedRegex(@"^[A-Z0-9-]{2,12}$")]
    private static partial Regex PrefixRegex();
}
