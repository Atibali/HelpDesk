using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Support;

public sealed class TicketAssignmentService(IHelpDeskDbContext dbContext, IAppCache? appCache = null) : ITicketAssignmentService
{
    private static readonly SemaphoreSlim AssignmentGate = new(1, 1);

    private sealed class CandidateState
    {
        public required User User { get; init; }
        public SupportProfile? Profile { get; init; }
        public required IReadOnlyList<TicketCategory> Skills { get; init; }
        public int? DepartmentId { get; init; }
        public string? DepartmentName { get; init; }
        public bool CanHandleCrossDepartment { get; init; }
        public int ActiveCount { get; set; }
        public int MaxCapacity { get; init; }
        public DateTime? LastAssignedAtUtc { get; set; }
        public int AssignSequence { get; set; }

        public bool HasSkill(TicketCategory category) => Skills.Contains(category);
    }

    /// <summary>
    /// Serializes assignment critical sections across concurrent requests in the same application instance.
    /// </summary>
    public static async Task<T> ExecuteWithAssignmentLockAsync<T>(
        Func<Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        await AssignmentGate.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            AssignmentGate.Release();
        }
    }

    public async Task<bool> TryAssignTicketAsync(
        Ticket ticket,
        int? previousAssignedUserId = null,
        bool isReassignment = false,
        CancellationToken cancellationToken = default)
    {
        if (ticket.ReviewStatus is not (ReviewStatus.Approved or ReviewStatus.NotRequired))
        {
            return false;
        }

        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return false;
        }

        if (!isReassignment && ticket.AssignedToUserId.HasValue)
        {
            return false;
        }

        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (!autoAssignEnabled)
        {
            QueueTicket(ticket, "Automatic assignment is currently disabled.", nowUtc);
            return false;
        }

        var candidates = await LoadEligibleCandidatesAsync(defaultCap, excludeTicketId: ticket.Id, cancellationToken);
        var (chosen, isCrossDepartment) = SelectBestCandidate(candidates, ticket.DepartmentId, ticket.Category);

        if (chosen is null)
        {
            QueueTicket(ticket, BuildNoCandidateReason(ticket), nowUtc);
            return false;
        }

        ApplyAssignment(ticket, chosen, previousAssignedUserId, isReassignment, isCrossDepartment, nowUtc);
        return true;
    }

    public async Task<ServiceResult<QueueProcessResultDto>> ProcessWaitingQueueAsync(
        CancellationToken cancellationToken = default)
    {
        return await ExecuteWithAssignmentLockAsync(
            () => dbContext.ExecuteInSerializableTransactionAsync(
                ct => ProcessWaitingQueueCoreAsync(ct),
                cancellationToken),
            cancellationToken);
    }

    private async Task<ServiceResult<QueueProcessResultDto>> ProcessWaitingQueueCoreAsync(
        CancellationToken cancellationToken)
    {
        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);

        var queuedTickets = await dbContext.Tickets
            .Include(t => t.Department)
            .Where(t => t.IsQueuedForAssignment &&
                        t.AssignedToUserId == null &&
                        (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired) &&
                        t.Status != TicketStatus.Resolved &&
                        t.Status != TicketStatus.Closed)
            .OrderByDescending(t => (int)t.Priority)
            .ThenBy(t => t.QueuedAtUtc ?? t.CreatedAtUtc)
            .ThenBy(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);

        if (queuedTickets.Count == 0 || !autoAssignEnabled)
        {
            return ServiceResult<QueueProcessResultDto>.Ok(
                new QueueProcessResultDto(0, 0, queuedTickets.Count),
                autoAssignEnabled ? "Waiting queue is empty." : "Auto-assignment is disabled.");
        }

        var candidates = await LoadEligibleCandidatesAsync(defaultCap, excludeTicketId: null, cancellationToken);
        var nowUtc = DateTime.UtcNow;
        var assignedCount = 0;
        var sequenceCounter = 0;

        foreach (var ticket in queuedTickets)
        {
            var (chosen, isCrossDepartment) = SelectBestCandidate(candidates, ticket.DepartmentId, ticket.Category);
            if (chosen is null)
            {
                // Continue evaluating remaining queued tickets; another ticket may match a different department or skill.
                continue;
            }

            var assignTime = nowUtc.AddTicks(assignedCount);
            ApplyAssignment(ticket, chosen, previousAssignedUserId: null, isReassignment: false, isCrossDepartment, assignTime);
            chosen.ActiveCount += 1;
            chosen.LastAssignedAtUtc = assignTime;
            chosen.AssignSequence = ++sequenceCounter;
            assignedCount += 1;
        }

        if (assignedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            appCache?.Invalidate("support.overview", "support.dashboard", "support.queue", "dashboards.admin");
        }

        var remaining = queuedTickets.Count - assignedCount;
        var message = assignedCount > 0
            ? $"Assigned {assignedCount} queued ticket(s). {remaining} remaining in queue."
            : "No eligible support members match queued tickets with available capacity right now.";

        return ServiceResult<QueueProcessResultDto>.Ok(
            new QueueProcessResultDto(queuedTickets.Count, assignedCount, remaining),
            message);
    }

    public async Task<ServiceResult<AssignmentQueueOverviewDto>> GetQueueOverviewAsync(
        int queuedPage = 1,
        int queuedPageSize = 10,
        int recentLogsPage = 1,
        int recentLogsPageSize = 10,
        CancellationToken cancellationToken = default,
        bool includeRecentLogs = true)
    {
        var normalizedKey = $"{queuedPage}:{queuedPageSize}:{recentLogsPage}:{recentLogsPageSize}:{includeRecentLogs}";
        if (appCache is not null)
            return await appCache.GetOrCreateAsync("support.queue", normalizedKey, TimeSpan.FromMinutes(2),
                () => LoadQueueOverviewAsync(queuedPage, queuedPageSize, recentLogsPage, recentLogsPageSize, cancellationToken, includeRecentLogs));
        return await LoadQueueOverviewAsync(queuedPage, queuedPageSize, recentLogsPage, recentLogsPageSize, cancellationToken, includeRecentLogs);
    }

    private async Task<ServiceResult<AssignmentQueueOverviewDto>> LoadQueueOverviewAsync(
        int queuedPage, int queuedPageSize, int recentLogsPage, int recentLogsPageSize, CancellationToken cancellationToken, bool includeRecentLogs)
    {
        var (_, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        queuedPage = queuedPage < 1 ? 1 : queuedPage;
        queuedPageSize = queuedPageSize is >= 1 and <= 100 ? queuedPageSize : 10;
        recentLogsPage = recentLogsPage < 1 ? 1 : recentLogsPage;
        recentLogsPageSize = recentLogsPageSize is >= 1 and <= 100 ? recentLogsPageSize : 10;

        var queuedQuery = dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.IsQueuedForAssignment &&
                        t.AssignedToUserId == null &&
                        (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired) &&
                        t.Status != TicketStatus.Resolved &&
                        t.Status != TicketStatus.Closed);

        var priorityCounts = await queuedQuery
            .GroupBy(t => t.Priority)
            .Select(g => new { Priority = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var queuedTotalCount = priorityCounts.Sum(x => x.Count);
        var queuedOffset = (queuedPage - 1) * queuedPageSize;

        var pagedQueuedRows = await queuedQuery
            .OrderByDescending(t => (int)t.Priority)
            .ThenBy(t => t.QueuedAtUtc ?? t.CreatedAtUtc)
            .ThenBy(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .Skip(queuedOffset)
            .Take(queuedPageSize)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                Category = t.Category.ToString(),
                Priority = t.Priority.ToString(),
                DepartmentName = t.Department.Name,
                CreatedByName = t.CreatedByUser.FullName,
                QueuedAtUtc = t.QueuedAtUtc ?? t.CreatedAtUtc,
                t.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var pagedQueuedTickets = pagedQueuedRows
            .Select((t, index) => new QueuedTicketDto(
                QueuePosition: queuedOffset + index + 1,
                TicketId: t.Id,
                TicketNumber: t.TicketNumber,
                Title: t.Title,
                Category: t.Category,
                Priority: t.Priority,
                DepartmentName: t.DepartmentName,
                CreatedByName: t.CreatedByName,
                QueuedAtUtc: t.QueuedAtUtc,
                CreatedAtUtc: t.CreatedAtUtc))
            .ToList();

        var recentLogsTotalCount = 0;
        var recentLogs = new List<AssignmentLogItemDto>();
        if (includeRecentLogs)
        {
            recentLogsTotalCount = await dbContext.TicketAssignmentLogs
                .AsNoTracking()
                .CountAsync(cancellationToken);

            recentLogs = await dbContext.TicketAssignmentLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAtUtc)
                .ThenByDescending(l => l.Id)
                .Skip((recentLogsPage - 1) * recentLogsPageSize)
                .Take(recentLogsPageSize)
                .Select(l => new AssignmentLogItemDto(
                    l.Id,
                    l.TicketId,
                    l.Ticket.TicketNumber,
                    l.EventType.ToString(),
                    l.AssignedToUser != null ? l.AssignedToUser.FullName : null,
                    l.PreviousAssignedToUser != null ? l.PreviousAssignedToUser.FullName : null,
                    l.Reason,
                    l.SupportWorkloadAtTime,
                    l.CreatedAtUtc))
                .ToListAsync(cancellationToken);
        }

        var overview = new AssignmentQueueOverviewDto(
            AutoAssignmentEnabled: autoAssignEnabled,
            QueuedCount: queuedTotalCount,
            CriticalQueuedCount: priorityCounts.Where(x => x.Priority == TicketPriority.Critical).Sum(x => x.Count),
            HighQueuedCount: priorityCounts.Where(x => x.Priority == TicketPriority.High).Sum(x => x.Count),
            MediumQueuedCount: priorityCounts.Where(x => x.Priority == TicketPriority.Medium).Sum(x => x.Count),
            LowQueuedCount: priorityCounts.Where(x => x.Priority == TicketPriority.Low).Sum(x => x.Count),
            QueuedTickets: pagedQueuedTickets,
            RecentAssignmentLogs: recentLogs,
            QueuedPage: queuedPage,
            QueuedPageSize: queuedPageSize,
            QueuedTotalCount: queuedTotalCount,
            RecentLogsPage: recentLogsPage,
            RecentLogsPageSize: recentLogsPageSize,
            RecentLogsTotalCount: recentLogsTotalCount);

        return ServiceResult<AssignmentQueueOverviewDto>.Ok(overview);
    }

    private async Task<List<CandidateState>> LoadEligibleCandidatesAsync(
        int defaultCapacity,
        int? excludeTicketId,
        CancellationToken cancellationToken)
    {
        var supportUsers = await dbContext.Users
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .Where(u => u.IsActive && u.RoleId == (int)UserRole.SupportTeam)
            .ToListAsync(cancellationToken);

        var eligibleUsers = supportUsers
            .Where(u => (u.Department == null || u.Department.IsActive) &&
                        (u.SupportProfile?.IsAvailable ?? true) &&
                        (u.SupportProfile?.IsEligibleForAutoAssign ?? true))
            .ToList();

        if (eligibleUsers.Count == 0)
        {
            return [];
        }

        var userIds = eligibleUsers.Select(u => u.Id).ToList();

        var workloadQuery = dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToUserId.HasValue &&
                        userIds.Contains(t.AssignedToUserId.Value) &&
                        SupportEligibilityService.ActiveWorkloadStatuses.Contains(t.Status));

        if (excludeTicketId.HasValue)
        {
            workloadQuery = workloadQuery.Where(t => t.Id != excludeTicketId.Value);
        }

        var workloads = await workloadQuery
            .GroupBy(t => t.AssignedToUserId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

        var candidates = new List<CandidateState>();
        foreach (var user in eligibleUsers)
        {
            var profile = user.SupportProfile;
            var skills = profile?.GetEffectiveSkills() ?? [];
            if (skills.Count == 0)
            {
                continue;
            }

            var maxCap = profile is { MaxActiveTickets: > 0 } ? profile.MaxActiveTickets : defaultCapacity;
            var activeCount = workloads.GetValueOrDefault(user.Id, 0);
            if (activeCount < maxCap)
            {
                candidates.Add(new CandidateState
                {
                    User = user,
                    Profile = profile,
                    Skills = skills,
                    DepartmentId = user.DepartmentId,
                    DepartmentName = user.Department?.Name,
                    CanHandleCrossDepartment = profile?.CanHandleCrossDepartment ?? true,
                    ActiveCount = activeCount,
                    MaxCapacity = maxCap,
                    LastAssignedAtUtc = profile?.LastAssignedAtUtc,
                    AssignSequence = 0
                });
            }
        }

        return candidates;
    }

    private static (CandidateState? Candidate, bool IsCrossDepartment) SelectBestCandidate(
        List<CandidateState> candidates,
        int ticketDepartmentId,
        TicketCategory category)
    {
        var qualified = candidates
            .Where(c => c.ActiveCount < c.MaxCapacity && c.HasSkill(category))
            .ToList();

        if (qualified.Count == 0)
        {
            return (null, false);
        }

        var ownDepartmentCandidates = qualified
            .Where(c => c.DepartmentId == ticketDepartmentId)
            .ToList();

        if (ownDepartmentCandidates.Count > 0)
        {
            var ownBest = OrderByWorkloadAndTieBreaker(ownDepartmentCandidates);
            return (ownBest, false);
        }

        var crossDepartmentCandidates = qualified
            .Where(c => c.DepartmentId != ticketDepartmentId && c.CanHandleCrossDepartment)
            .ToList();

        if (crossDepartmentCandidates.Count > 0)
        {
            var crossBest = OrderByWorkloadAndTieBreaker(crossDepartmentCandidates);
            return (crossBest, true);
        }

        return (null, false);
    }

    private static CandidateState? OrderByWorkloadAndTieBreaker(IEnumerable<CandidateState> pool)
    {
        return pool
            .OrderBy(c => c.ActiveCount)
            .ThenBy(c => c.LastAssignedAtUtc ?? DateTime.MinValue)
            .ThenBy(c => c.AssignSequence)
            .ThenBy(c => c.User.Id)
            .FirstOrDefault();
    }

    private void ApplyAssignment(
        Ticket ticket,
        CandidateState chosen,
        int? previousAssignedUserId,
        bool isReassignment,
        bool isCrossDepartment,
        DateTime nowUtc)
    {
        var eventType = isReassignment ? AssignmentEventType.Reassigned : AssignmentEventType.AutoAssigned;
        var auditType = isReassignment ? AuditActionType.Reassigned : AuditActionType.Assigned;
        var newWorkload = chosen.ActiveCount + 1;

        ticket.AssignedToUserId = chosen.User.Id;
        ticket.AssignedAtUtc = nowUtc;
        if (ticket.Status == TicketStatus.Open)
        {
            ticket.Status = TicketStatus.Assigned;
        }
        ticket.IsQueuedForAssignment = false;
        ticket.QueuedAtUtc = null;
        ticket.UpdatedAtUtc = nowUtc;

        if (chosen.Profile is not null)
        {
            chosen.Profile.LastAssignedAtUtc = nowUtc;
            chosen.Profile.UpdatedAtUtc = nowUtc;
        }

        var actionVerb = isReassignment ? "Reassigned automatically" : "Auto-assigned";
        var ticketDeptName = ticket.Department?.Name ?? $"Department #{ticket.DepartmentId}";
        var memberDeptName = chosen.DepartmentName ?? "Unassigned Dept";
        var scopeNote = isCrossDepartment
            ? $"cross-department fallback from {memberDeptName} for {ticketDeptName}"
            : $"same-department ({ticketDeptName})";

        var reason = $"{actionVerb} to {chosen.User.FullName} ({scopeNote}, {ticket.Category} skill, {newWorkload}/{chosen.MaxCapacity} active).";

        dbContext.TicketAssignmentLogs.Add(new TicketAssignmentLog
        {
            Ticket = ticket,
            AssignedToUserId = chosen.User.Id,
            PreviousAssignedToUserId = previousAssignedUserId,
            EventType = eventType,
            Reason = reason,
            SupportWorkloadAtTime = newWorkload,
            CreatedAtUtc = nowUtc
        });

        dbContext.TicketAuditLogs.Add(new TicketAuditLog
        {
            Ticket = ticket,
            TicketNumber = ticket.TicketNumber,
            ActorUserId = null,
            ActorName = "System (Auto-Assignment)",
            ActorRole = "System",
            ActionType = auditType,
            FieldName = "AssignedToUserId",
            NewValue = chosen.User.FullName,
            Notes = reason,
            IsRestricted = false,
            CreatedAtUtc = nowUtc
        });

        dbContext.Notifications.Add(new Notification
        {
            RecipientUserId = chosen.User.Id,
            Ticket = ticket,
            EventType = NotificationEventType.TicketAssigned,
            Title = $"{ticket.TicketNumber} assigned to you",
            Message = $"Ticket \"{ticket.Title}\" ({ticket.Priority} priority, {ticket.Category}) has been assigned to you.",
            CreatedAtUtc = nowUtc
        });

        if (ticket.CreatedByUserId != chosen.User.Id)
        {
            dbContext.Notifications.Add(new Notification
            {
                RecipientUserId = ticket.CreatedByUserId,
                Ticket = ticket,
                EventType = NotificationEventType.TicketAssigned,
                Title = $"{ticket.TicketNumber} assigned to {chosen.User.FullName}",
                Message = $"Your ticket \"{ticket.Title}\" is now assigned to {chosen.User.FullName}.",
                CreatedAtUtc = nowUtc
            });
        }
    }

    private void QueueTicket(Ticket ticket, string reason, DateTime nowUtc)
    {
        var alreadyQueued = ticket.IsQueuedForAssignment;

        ticket.AssignedToUserId = null;
        ticket.AssignedAtUtc = null;
        ticket.IsQueuedForAssignment = true;
        ticket.QueuedAtUtc ??= nowUtc;
        ticket.UpdatedAtUtc = nowUtc;

        if (alreadyQueued)
        {
            return;
        }

        dbContext.TicketAssignmentLogs.Add(new TicketAssignmentLog
        {
            Ticket = ticket,
            AssignedToUserId = null,
            EventType = AssignmentEventType.Queued,
            Reason = reason,
            CreatedAtUtc = nowUtc
        });

        dbContext.TicketAuditLogs.Add(new TicketAuditLog
        {
            Ticket = ticket,
            TicketNumber = ticket.TicketNumber,
            ActorUserId = null,
            ActorName = "System (Auto-Assignment)",
            ActorRole = "System",
            ActionType = AuditActionType.Queued,
            FieldName = "AssignmentState",
            NewValue = "Queued",
            Notes = reason,
            IsRestricted = false,
            CreatedAtUtc = nowUtc
        });

        dbContext.Notifications.Add(new Notification
        {
            RecipientUserId = ticket.CreatedByUserId,
            Ticket = ticket,
            EventType = NotificationEventType.TicketQueued,
            Title = $"{ticket.TicketNumber} waiting in assignment queue",
            Message = $"No eligible {ticket.Category} support member has capacity right now. Your ticket \"{ticket.Title}\" has been queued by priority.",
            CreatedAtUtc = nowUtc
        });
    }

    private static string BuildNoCandidateReason(Ticket ticket)
    {
        var deptName = ticket.Department?.Name ?? $"Department #{ticket.DepartmentId}";
        return $"No available support member in {deptName} or eligible cross-department fallback has the {ticket.Category} skill and available capacity.";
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
}
