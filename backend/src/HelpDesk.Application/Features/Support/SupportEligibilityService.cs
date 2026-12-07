using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Support;

public sealed class SupportEligibilityService(
    IHelpDeskDbContext dbContext,
    ITicketAssignmentService? assignmentService = null) : ISupportEligibilityService
{
    public static readonly TicketStatus[] ActiveWorkloadStatuses =
    [
        TicketStatus.Assigned,
        TicketStatus.InProgress,
        TicketStatus.Reopened
    ];

    public async Task<ServiceResult<SupportOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken = default)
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

    public async Task<ServiceResult<SupportMemberStatusDto>> UpdateMyAvailabilityAsync(
        int userId,
        bool isAvailable,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.SupportProfile)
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

        var user = await dbContext.Users
            .Include(u => u.SupportProfile)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return ServiceResult<SupportMemberStatusDto>.Fail("Support member not found.", ServiceErrorType.NotFound);

        if (user.RoleId != (int)UserRole.SupportTeam)
            return ServiceResult<SupportMemberStatusDto>.Fail("Selected user is not a Support Team member.");

        var now = DateTime.UtcNow;
        if (user.SupportProfile is null)
        {
            user.SupportProfile = new SupportProfile
            {
                UserId = user.Id,
                IsAvailable = request.IsAvailable,
                IsEligibleForAutoAssign = request.IsEligibleForAutoAssign,
                MaxActiveTickets = request.MaxActiveTickets,
                SpecialtyCategory = request.SpecialtyCategory,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }
        else
        {
            user.SupportProfile.IsAvailable = request.IsAvailable;
            user.SupportProfile.IsEligibleForAutoAssign = request.IsEligibleForAutoAssign;
            user.SupportProfile.MaxActiveTickets = request.MaxActiveTickets;
            user.SupportProfile.SpecialtyCategory = request.SpecialtyCategory;
            user.SupportProfile.UpdatedAtUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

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

        if (request.AutoAssignmentEnabled && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var overview = await GetOverviewAsync(cancellationToken);
        return ServiceResult<SupportCapacitySummaryDto>.Ok(
            overview.Data!.Summary,
            "Support capacity settings updated.");
    }

    public async Task<IReadOnlyList<SupportMemberStatusDto>> GetEligibleCandidatesAsync(
        TicketCategory? category = null,
        CancellationToken cancellationToken = default)
    {
        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        if (!autoAssignEnabled)
        {
            return [];
        }

        var members = await BuildMemberStatusesAsync(defaultCap, cancellationToken);
        var categoryName = category?.ToString();

        return members
            .Where(m => m.IsCurrentlyEligible)
            .OrderByDescending(m => categoryName is not null && m.SpecialtyCategory == categoryName)
            .ThenBy(m => m.ActiveTicketCount)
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
            .Include(u => u.SupportProfile)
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
            var maxCap = profile?.MaxActiveTickets ?? defaultCapacity;
            var activeCount = workloadCounts.GetValueOrDefault(u.Id, 0);
            var remaining = Math.Max(0, maxCap - activeCount);

            var (eligible, reason) = EvaluateEligibility(u.IsActive, isAvailable, isAutoEligible, activeCount, maxCap);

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
                SpecialtyCategory: profile?.SpecialtyCategory?.ToString(),
                LastAssignedAtUtc: profile?.LastAssignedAtUtc);
        }).ToList();
    }

    private static (bool Eligible, string Reason) EvaluateEligibility(
        bool isUserActive,
        bool isAvailable,
        bool isAutoEligible,
        int activeCount,
        int maxCapacity)
    {
        if (!isUserActive) return (false, "Account inactive");
        if (!isAutoEligible) return (false, "Auto-assignment disabled");
        if (!isAvailable) return (false, "Marked unavailable");
        if (activeCount >= maxCapacity) return (false, "At capacity");
        return (true, "Eligible");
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
