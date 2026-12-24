using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Support;

public sealed class SupportEligibilityService(
    IHelpDeskDbContext dbContext,
    ITicketAssignmentService? assignmentService = null,
    IAppCache? appCache = null) : ISupportEligibilityService
{
    public static readonly TicketStatus[] ActiveWorkloadStatuses =
    [
        TicketStatus.Assigned,
        TicketStatus.InProgress,
        TicketStatus.Reopened
    ];

    public async Task<ServiceResult<SupportOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken = default)
        => appCache is null
            ? await LoadOverviewAsync(cancellationToken)
            : await appCache.GetOrCreateAsync("support.overview", "all", TimeSpan.FromMinutes(2), () => LoadOverviewAsync(cancellationToken));

    private async Task<ServiceResult<SupportOverviewDto>> LoadOverviewAsync(CancellationToken cancellationToken)
    {
        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        var members = await BuildMemberStatusesAsync(defaultCap, cancellationToken);

        var summary = new SupportCapacitySummaryDto(
            TotalMembers: members.Count,
            AvailableCount: members.Count(m => m.IsUserActive && m.IsAvailable),
            EligibleNowCount: members.Count(m => m.IsCurrentlyEligible),
            AtCapacityCount: members.Count(m => m.IsUserActive && m.ActiveTicketCount >= m.MaxActiveTickets),
            DefaultSupportCapacity: defaultCap,
            AutoAssignmentEnabled: autoAssignEnabled);

        return ServiceResult<SupportOverviewDto>.Ok(new SupportOverviewDto(summary, members));
    }

    public async Task<ServiceResult<SupportMemberStatusDto>> GetMyStatusAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var (defaultCap, _) = await LoadSettingsAsync(cancellationToken);
        var members = await BuildMemberStatusesAsync(defaultCap, cancellationToken, userId);
        var me = members.FirstOrDefault();

        if (me is null)
        {
            return ServiceResult<SupportMemberStatusDto>.Fail(
                "Support profile was not found for the current user.",
                ServiceErrorType.NotFound);
        }

        return ServiceResult<SupportMemberStatusDto>.Ok(me);
    }

    public async Task<ServiceResult<SupportDashboardDto>> GetMyDashboardAsync(
        int userId,
        int page = 1,
        int pageSize = 10,
        TicketStatus? status = null,
        bool activeOnly = false,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = page > 0 ? page : 1;
        var normalizedSize = pageSize is >= 1 and <= 100 ? pageSize : 10;
        var cacheKey = $"{userId}:{normalizedPage}:{normalizedSize}:{status}:{activeOnly}:{search?.Trim().ToLowerInvariant()}";
        if (appCache is not null)
            return await appCache.GetOrCreateAsync("support.dashboard", cacheKey, TimeSpan.FromMinutes(2),
                () => LoadMyDashboardAsync(userId, page, pageSize, status, activeOnly, search, cancellationToken));
        return await LoadMyDashboardAsync(userId, page, pageSize, status, activeOnly, search, cancellationToken);
    }

    private async Task<ServiceResult<SupportDashboardDto>> LoadMyDashboardAsync(
        int userId, int page, int pageSize, TicketStatus? status, bool activeOnly, string? search, CancellationToken cancellationToken)
    {
        var profileResult = await GetMyStatusAsync(userId, cancellationToken);
        if (!profileResult.Succeeded)
            return ServiceResult<SupportDashboardDto>.Fail(profileResult.Message, profileResult.ErrorType);

        var profile = profileResult.Data!;
        page = page > 0 ? page : 1;
        pageSize = pageSize is >= 1 and <= 100 ? pageSize : 10;

        var assignedQuery = dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToUserId == userId);
        var statusPriorityCounts = await assignedQuery
            .GroupBy(t => new { t.Status, t.Priority })
            .Select(g => new { g.Key.Status, g.Key.Priority, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var activeCount = statusPriorityCounts
            .Where(g => ActiveWorkloadStatuses.Contains(g.Status))
            .Sum(g => g.Count);
        var criticalActiveCount = statusPriorityCounts
            .Where(g => ActiveWorkloadStatuses.Contains(g.Status) && g.Priority == TicketPriority.Critical)
            .Sum(g => g.Count);
        var highActiveCount = statusPriorityCounts
            .Where(g => ActiveWorkloadStatuses.Contains(g.Status) && g.Priority == TicketPriority.High)
            .Sum(g => g.Count);

        var utilization = profile.MaxActiveTickets > 0
            ? Math.Round((double)activeCount / profile.MaxActiveTickets * 100, 1)
            : 0;

        var workload = new SupportWorkloadStatsDto(
            ActiveCount: activeCount,
            AssignedCount: CountStatus(TicketStatus.Assigned),
            InProgressCount: CountStatus(TicketStatus.InProgress),
            ReopenedCount: CountStatus(TicketStatus.Reopened),
            ResolvedCount: CountStatus(TicketStatus.Resolved),
            ClosedCount: CountStatus(TicketStatus.Closed),
            CriticalActiveCount: criticalActiveCount,
            HighActiveCount: highActiveCount,
            UtilizationPercent: Math.Min(100, utilization));

        var term = search?.Trim().ToLowerInvariant();
        var ticketsQuery = assignedQuery;
        if (activeOnly)
        {
            ticketsQuery = ticketsQuery.Where(t => ActiveWorkloadStatuses.Contains(t.Status));
        }
        else if (status.HasValue)
        {
            ticketsQuery = ticketsQuery.Where(t => t.Status == status.Value);
        }

        if (!string.IsNullOrEmpty(term))
        {
            ticketsQuery = ticketsQuery.Where(t =>
                t.TicketNumber.ToLower().Contains(term) ||
                t.Title.ToLower().Contains(term) ||
                t.Department.Name.ToLower().Contains(term) ||
                t.CreatedByUser.FullName.ToLower().Contains(term) ||
                t.Category.ToString().ToLower().Contains(term));
        }

        var totalCount = await ticketsQuery.CountAsync(cancellationToken);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Min(page, totalPages);
        var ticketRows = await ticketsQuery
            .OrderBy(t => ActiveWorkloadStatuses.Contains(t.Status) ? 0 : 1)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                t.ReviewStatus,
                DepartmentName = t.Department.Name,
                CreatedByName = t.CreatedByUser.FullName,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.AssignedAtUtc,
                AttachmentCount = t.Attachments.Count,
                CommentCount = t.Comments.Count
            })
            .ToListAsync(cancellationToken);

        var tickets = ticketRows.Select(t => new SupportAssignedTicketDto(
            Id: t.Id,
            TicketNumber: t.TicketNumber,
            Title: t.Title,
            Category: t.Category.ToString(),
            Priority: t.Priority.ToString(),
            Status: t.Status.ToString(),
            ReviewStatus: t.ReviewStatus.ToString(),
            DepartmentName: t.DepartmentName,
            CreatedByName: t.CreatedByName,
            CreatedAtUtc: t.CreatedAtUtc,
            UpdatedAtUtc: t.UpdatedAtUtc,
            AssignedAtUtc: t.AssignedAtUtc,
            AttachmentCount: t.AttachmentCount,
            CommentCount: t.CommentCount,
            CanStartWork: TicketWorkflowRules.CanTransition(t.Status, TicketStatus.InProgress),
            CanResolve: TicketWorkflowRules.CanTransition(t.Status, TicketStatus.Resolved),
            CanClose: false,
            CanComment: t.Status != TicketStatus.Closed)).ToList();
        var pagedTickets = new PagedResult<SupportAssignedTicketDto>(tickets, totalCount, page, pageSize);

        return ServiceResult<SupportDashboardDto>.Ok(new SupportDashboardDto(profile, workload, pagedTickets));

        int CountStatus(TicketStatus ticketStatus) =>
            statusPriorityCounts.Where(g => g.Status == ticketStatus).Sum(g => g.Count);
    }

    public async Task<ServiceResult<IReadOnlyList<SupportAssignedTicketDto>>> GetMyAssignedTicketsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var profileResult = await GetMyStatusAsync(userId, cancellationToken);
        if (!profileResult.Succeeded)
            return ServiceResult<IReadOnlyList<SupportAssignedTicketDto>>.Fail(profileResult.Message, profileResult.ErrorType);

        var tickets = await LoadAssignedTicketsAsync(userId, cancellationToken);
        return ServiceResult<IReadOnlyList<SupportAssignedTicketDto>>.Ok(tickets);
    }

    private async Task<IReadOnlyList<SupportAssignedTicketDto>> LoadAssignedTicketsAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToUserId == userId)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                t.Category,
                t.Priority,
                t.Status,
                t.ReviewStatus,
                DepartmentName = t.Department.Name,
                CreatedByName = t.CreatedByUser.FullName,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.AssignedAtUtc,
                AttachmentCount = t.Attachments.Count,
                CommentCount = t.Comments.Count
            })
            .ToListAsync(cancellationToken);

        return rows
            .OrderBy(t => ActiveWorkloadStatuses.Contains(t.Status) ? 0 : 1)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
            .Select(t => new SupportAssignedTicketDto(
                Id: t.Id,
                TicketNumber: t.TicketNumber,
                Title: t.Title,
                Category: t.Category.ToString(),
                Priority: t.Priority.ToString(),
                Status: t.Status.ToString(),
                ReviewStatus: t.ReviewStatus.ToString(),
                DepartmentName: t.DepartmentName,
                CreatedByName: t.CreatedByName,
                CreatedAtUtc: t.CreatedAtUtc,
                UpdatedAtUtc: t.UpdatedAtUtc,
                AssignedAtUtc: t.AssignedAtUtc,
                AttachmentCount: t.AttachmentCount,
                CommentCount: t.CommentCount,
                CanStartWork: TicketWorkflowRules.CanTransition(t.Status, TicketStatus.InProgress),
                CanResolve: TicketWorkflowRules.CanTransition(t.Status, TicketStatus.Resolved),
                CanClose: false,
                CanComment: t.Status != TicketStatus.Closed))
            .ToList();
    }

    public async Task<ServiceResult<SupportMemberStatusDto>> UpdateMyAvailabilityAsync(
        int userId,
        bool isAvailable,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive || user.RoleId != (int)UserRole.SupportTeam)
        {
            return ServiceResult<SupportMemberStatusDto>.Fail(
                "Only active support team members can update their availability.",
                ServiceErrorType.Forbidden);
        }

        var (defaultCap, _) = await LoadSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;

        if (user.SupportProfile is null)
        {
            user.SupportProfile = new SupportProfile
            {
                UserId = user.Id,
                IsAvailable = isAvailable,
                IsEligibleForAutoAssign = true,
                MaxActiveTickets = defaultCap,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }
        else
        {
            user.SupportProfile.IsAvailable = isAvailable;
            user.SupportProfile.UpdatedAtUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("support.overview", "support.dashboard", "support.queue", "dashboards.admin");

        if (isAvailable && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var updated = (await BuildMemberStatusesAsync(defaultCap, cancellationToken, userId)).First();
        var msg = isAvailable ? "You are now marked available for ticket assignments." : "You are now marked unavailable.";
        return ServiceResult<SupportMemberStatusDto>.Ok(updated, msg);
    }

    public async Task<ServiceResult<SupportMemberStatusDto>> UpdateMemberConfigAsync(
        int userId,
        UpdateSupportMemberConfigRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.MaxActiveTickets < 1 || request.MaxActiveTickets > 50)
            return ServiceResult<SupportMemberStatusDto>.Fail("Max active tickets must be between 1 and 50.");

        if (request.SpecialtyCategory.HasValue && !Enum.IsDefined(request.SpecialtyCategory.Value))
            return ServiceResult<SupportMemberStatusDto>.Fail("Invalid specialty category.");

        if (request.SkillCategories is not null && request.SkillCategories.Any(c => !Enum.IsDefined(c)))
            return ServiceResult<SupportMemberStatusDto>.Fail("Invalid technical skill category.");

        var user = await dbContext.Users
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return ServiceResult<SupportMemberStatusDto>.Fail("Support member not found.", ServiceErrorType.NotFound);

        if (user.RoleId != (int)UserRole.SupportTeam)
            return ServiceResult<SupportMemberStatusDto>.Fail("Selected user is not a Support Team member.");

        var effectiveSkills = ResolveEffectiveSkills(request.SkillCategories, request.SpecialtyCategory);
        var now = DateTime.UtcNow;

        if (user.SupportProfile is null)
        {
            user.SupportProfile = new SupportProfile
            {
                UserId = user.Id,
                IsAvailable = request.IsAvailable,
                IsEligibleForAutoAssign = request.IsEligibleForAutoAssign,
                CanHandleCrossDepartment = request.CanHandleCrossDepartment ?? true,
                MaxActiveTickets = request.MaxActiveTickets,
                SpecialtyCategory = effectiveSkills.Count > 0 ? effectiveSkills[0] : null,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
                Skills = effectiveSkills
                    .Select(c => new SupportMemberSkill { Category = c, CreatedAtUtc = now })
                    .ToList()
            };
        }
        else
        {
            user.SupportProfile.IsAvailable = request.IsAvailable;
            user.SupportProfile.IsEligibleForAutoAssign = request.IsEligibleForAutoAssign;
            if (request.CanHandleCrossDepartment.HasValue)
            {
                user.SupportProfile.CanHandleCrossDepartment = request.CanHandleCrossDepartment.Value;
            }
            user.SupportProfile.MaxActiveTickets = request.MaxActiveTickets;
            user.SupportProfile.SpecialtyCategory = effectiveSkills.Count > 0 ? effectiveSkills[0] : null;
            user.SupportProfile.UpdatedAtUtc = now;

            SyncSkills(user.SupportProfile, effectiveSkills, now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("support.overview", "support.dashboard", "support.queue", "dashboards.admin");

        if (request.IsAvailable && request.IsEligibleForAutoAssign && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var (defaultCap, _) = await LoadSettingsAsync(cancellationToken);
        var updated = (await BuildMemberStatusesAsync(defaultCap, cancellationToken, userId)).First();
        return ServiceResult<SupportMemberStatusDto>.Ok(updated, "Support member configuration updated.");
    }

    public async Task<ServiceResult<SupportCapacitySummaryDto>> UpdateCapacitySettingsAsync(
        UpdateSupportSettingsRequest request,
        int adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (request.DefaultSupportCapacity < 1 || request.DefaultSupportCapacity > 50)
            return ServiceResult<SupportCapacitySummaryDto>.Fail("Default capacity must be between 1 and 50.");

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

        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("support.overview", "support.dashboard", "support.queue", "dashboards.admin");

        if (request.AutoAssignmentEnabled && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var overview = await GetOverviewAsync(cancellationToken);
        return ServiceResult<SupportCapacitySummaryDto>.Ok(
            overview.Data!.Summary,
            "Support capacity settings updated.");
    }

    public Task<IReadOnlyList<SupportMemberStatusDto>> GetEligibleCandidatesAsync(
        TicketCategory? category = null,
        CancellationToken cancellationToken = default)
        => GetEligibleCandidatesAsync(category, departmentId: null, cancellationToken);

    public async Task<IReadOnlyList<SupportMemberStatusDto>> GetEligibleCandidatesAsync(
        TicketCategory? category,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        if (!autoAssignEnabled)
        {
            return [];
        }

        var members = await BuildMemberStatusesAsync(defaultCap, cancellationToken);
        var categoryName = category?.ToString();

        var eligible = members
            .Where(m => m.IsCurrentlyEligible &&
                        (categoryName is null ||
                         (m.SkillCategories is not null &&
                          m.SkillCategories.Contains(categoryName, StringComparer.OrdinalIgnoreCase))))
            .ToList();

        if (departmentId.HasValue)
        {
            var ownDept = eligible.Where(m => m.DepartmentId == departmentId.Value).ToList();
            eligible = ownDept.Count > 0
                ? ownDept
                : eligible.Where(m => m.CanHandleCrossDepartment).ToList();
        }

        return eligible
            .OrderBy(m => m.ActiveTicketCount)
            .ThenBy(m => m.LastAssignedAtUtc ?? DateTime.MinValue)
            .ThenBy(m => m.UserId)
            .ToList();
    }

    private async Task<List<SupportMemberStatusDto>> BuildMemberStatusesAsync(
        int defaultCapacity,
        CancellationToken cancellationToken,
        int? onlyUserId = null)
    {
        var usersQuery = dbContext.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .Where(u => u.RoleId == (int)UserRole.SupportTeam);

        if (onlyUserId.HasValue)
            usersQuery = usersQuery.Where(u => u.Id == onlyUserId.Value);

        var supportUsers = await usersQuery
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var userIds = supportUsers.Select(u => u.Id).ToList();

        var workloadCounts = userIds.Count == 0
            ? new Dictionary<int, int>()
            : await dbContext.Tickets
                .AsNoTracking()
                .Where(t => t.AssignedToUserId.HasValue &&
                            userIds.Contains(t.AssignedToUserId.Value) &&
                            ActiveWorkloadStatuses.Contains(t.Status))
                .GroupBy(t => t.AssignedToUserId!.Value)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

        return supportUsers.Select(u =>
        {
            var profile = u.SupportProfile;
            var isAvailable = profile?.IsAvailable ?? true;
            var isAutoEligible = profile?.IsEligibleForAutoAssign ?? true;
            var canCrossDept = profile?.CanHandleCrossDepartment ?? true;
            var maxCap = profile is { MaxActiveTickets: > 0 } ? profile.MaxActiveTickets : defaultCapacity;
            var activeCount = workloadCounts.GetValueOrDefault(u.Id, 0);
            var remaining = Math.Max(0, maxCap - activeCount);
            var skills = profile?.GetEffectiveSkills() ?? [];
            var skillNames = skills.Select(s => s.ToString()).ToList();

            var (eligible, reason) = EvaluateEligibility(
                u.IsActive,
                u.Department == null || u.Department.IsActive,
                isAvailable,
                isAutoEligible,
                activeCount,
                maxCap,
                skills.Count);

            return new SupportMemberStatusDto(
                UserId: u.Id,
                EmployeeCode: u.EmployeeCode,
                FullName: u.FullName,
                Email: u.Email,
                DepartmentName: u.Department?.Name,
                IsUserActive: u.IsActive,
                IsAvailable: isAvailable,
                IsEligibleForAutoAssign: isAutoEligible,
                MaxActiveTickets: maxCap,
                ActiveTicketCount: activeCount,
                RemainingCapacity: remaining,
                IsCurrentlyEligible: eligible,
                EligibilityReason: reason,
                SpecialtyCategory: skills.Count > 0 ? skills[0].ToString() : profile?.SpecialtyCategory?.ToString(),
                LastAssignedAtUtc: profile?.LastAssignedAtUtc,
                DepartmentId: u.DepartmentId,
                SkillCategories: skillNames,
                CanHandleCrossDepartment: canCrossDept);
        }).ToList();
    }

    private static (bool Eligible, string Reason) EvaluateEligibility(
        bool isUserActive,
        bool isDepartmentActive,
        bool isAvailable,
        bool isAutoEligible,
        int activeCount,
        int maxCapacity,
        int skillCount)
    {
        if (!isUserActive) return (false, "Account inactive");
        if (!isDepartmentActive) return (false, "Department inactive");
        if (!isAutoEligible) return (false, "Auto-assignment disabled");
        if (!isAvailable) return (false, "Marked unavailable");
        if (activeCount >= maxCapacity) return (false, "At capacity");
        if (skillCount == 0) return (false, "No technical skills configured");
        return (true, "Eligible");
    }

    private static List<TicketCategory> ResolveEffectiveSkills(
        List<TicketCategory>? skillCategories,
        TicketCategory? specialtyCategory)
    {
        if (skillCategories is not null)
        {
            return skillCategories
                .Distinct()
                .OrderBy(c => (int)c)
                .ToList();
        }

        return specialtyCategory.HasValue ? [specialtyCategory.Value] : [];
    }

    private void SyncSkills(SupportProfile profile, List<TicketCategory> targetSkills, DateTime nowUtc)
    {
        var targetSet = targetSkills.ToHashSet();
        var toRemove = profile.Skills.Where(s => !targetSet.Contains(s.Category)).ToList();
        foreach (var existing in toRemove)
        {
            profile.Skills.Remove(existing);
            dbContext.SupportMemberSkills.Remove(existing);
        }

        var existingSet = profile.Skills.Select(s => s.Category).ToHashSet();
        foreach (var category in targetSkills)
        {
            if (!existingSet.Contains(category))
            {
                profile.Skills.Add(new SupportMemberSkill
                {
                    SupportProfile = profile,
                    Category = category,
                    CreatedAtUtc = nowUtc
                });
            }
        }
    }

    private async Task<(int DefaultCapacity, bool AutoAssignEnabled)> LoadSettingsAsync(CancellationToken cancellationToken)
    {
        var keys = new[] { SystemSettingKeys.DefaultSupportCapacity, SystemSettingKeys.AutoAssignmentEnabled };
        var settings = await dbContext.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.SettingKey))
            .ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue, cancellationToken);

        var defaultCap = settings.TryGetValue(SystemSettingKeys.DefaultSupportCapacity, out var rawCap) &&
                         int.TryParse(rawCap, out var parsedCap) && parsedCap >= 1
            ? parsedCap
            : 3;

        var autoEnabled = !settings.TryGetValue(SystemSettingKeys.AutoAssignmentEnabled, out var rawAuto) ||
                          !bool.TryParse(rawAuto, out var parsedAuto) ||
                          parsedAuto;

        return (defaultCap, autoEnabled);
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
}
