using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Support;

public sealed class TicketAssignmentService(IHelpDeskDbContext dbContext) : ITicketAssignmentService
{
    private sealed class CandidateState
    {
        public required User User { get; init; }
        public required SupportProfile Profile { get; init; }
        public int ActiveCount { get; set; }
        public int MaxCapacity { get; init; }
        public DateTime? LastAssignedAtUtc { get; set; }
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

        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (!autoAssignEnabled)
        {
            QueueTicket(ticket, "Automatic assignment is currently disabled.", nowUtc);
            return false;
        }

        var candidates = await LoadEligibleCandidatesAsync(defaultCap, excludeTicketId: ticket.Id, cancellationToken);
        var chosen = SelectBestCandidate(candidates, ticket.Category);

        if (chosen is null)
        {
            QueueTicket(ticket, "No eligible support member has available capacity.", nowUtc);
            return false;
        }

        ApplyAssignment(ticket, chosen, previousAssignedUserId, isReassignment, nowUtc);
        return true;
    }

    public async Task<ServiceResult<QueueProcessResultDto>> ProcessWaitingQueueAsync(
        CancellationToken cancellationToken = default)
    {
        var (defaultCap, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);

        var queuedTickets = await dbContext.Tickets
            .Where(t => t.IsQueuedForAssignment &&
                        t.AssignedToUserId == null &&
                        (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired) &&
                        t.Status != TicketStatus.Resolved &&
                        t.Status != TicketStatus.Closed)
            .OrderByDescending(t => (int)t.Priority)
            .ThenBy(t => t.QueuedAtUtc ?? t.CreatedAtUtc)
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

        foreach (var ticket in queuedTickets)
        {
            var chosen = SelectBestCandidate(candidates, ticket.Category);
            if (chosen is null)
            {
                break;
            }

            ApplyAssignment(ticket, chosen, previousAssignedUserId: null, isReassignment: false, nowUtc);
            chosen.ActiveCount += 1;
            chosen.LastAssignedAtUtc = nowUtc;
            assignedCount += 1;
        }

        if (assignedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var remaining = queuedTickets.Count - assignedCount;
        var message = assignedCount > 0
            ? $"Assigned {assignedCount} queued ticket(s). {remaining} remaining in queue."
            : "No eligible support members have capacity right now.";

        return ServiceResult<QueueProcessResultDto>.Ok(
            new QueueProcessResultDto(queuedTickets.Count, assignedCount, remaining),
            message);
    }

    public async Task<ServiceResult<AssignmentQueueOverviewDto>> GetQueueOverviewAsync(
        int queuedPage = 1,
        int queuedPageSize = 10,
        int recentLogsPage = 1,
        int recentLogsPageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var (_, autoAssignEnabled) = await LoadSettingsAsync(cancellationToken);
        queuedPage = queuedPage < 1 ? 1 : queuedPage;
        queuedPageSize = queuedPageSize is >= 1 and <= 100 ? queuedPageSize : 10;
        recentLogsPage = recentLogsPage < 1 ? 1 : recentLogsPage;
        recentLogsPageSize = recentLogsPageSize is >= 1 and <= 100 ? recentLogsPageSize : 10;

        var queuedRows = await dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.IsQueuedForAssignment &&
                        t.AssignedToUserId == null &&
                        (t.ReviewStatus == ReviewStatus.Approved || t.ReviewStatus == ReviewStatus.NotRequired) &&
                        t.Status != TicketStatus.Resolved &&
                        t.Status != TicketStatus.Closed)
            .OrderByDescending(t => (int)t.Priority)
            .ThenBy(t => t.QueuedAtUtc ?? t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Title,
                Category = t.Category.ToString(),
                Priority = t.Priority.ToString(),
                PriorityValue = t.Priority,
                DepartmentName = t.Department.Name,
                CreatedByName = t.CreatedByUser.FullName,
                QueuedAtUtc = t.QueuedAtUtc ?? t.CreatedAtUtc,
                t.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var queuedTickets = queuedRows
            .Select((t, index) => new QueuedTicketDto(
                QueuePosition: index + 1,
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
        var queuedTotalCount = queuedTickets.Count;
        var pagedQueuedTickets = queuedTickets
            .Skip((queuedPage - 1) * queuedPageSize)
            .Take(queuedPageSize)
            .ToList();

        var recentLogsTotalCount = await dbContext.TicketAssignmentLogs
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var recentLogs = await dbContext.TicketAssignmentLogs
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

        var overview = new AssignmentQueueOverviewDto(
            AutoAssignmentEnabled: autoAssignEnabled,
            QueuedCount: queuedTickets.Count,
            CriticalQueuedCount: queuedRows.Count(x => x.PriorityValue == TicketPriority.Critical),
            HighQueuedCount: queuedRows.Count(x => x.PriorityValue == TicketPriority.High),
            MediumQueuedCount: queuedRows.Count(x => x.PriorityValue == TicketPriority.Medium),
            LowQueuedCount: queuedRows.Count(x => x.PriorityValue == TicketPriority.Low),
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
            .Include(u => u.SupportProfile)
            .Where(u => u.IsActive && u.RoleId == (int)UserRole.SupportTeam)
            .ToListAsync(cancellationToken);

        var eligibleUsers = supportUsers
            .Where(u => (u.SupportProfile?.IsAvailable ?? true) && (u.SupportProfile?.IsEligibleForAutoAssign ?? true))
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
            if (profile is null)
            {
                profile = new SupportProfile
                {
                    UserId = user.Id,
                    IsAvailable = true,
                    IsEligibleForAutoAssign = true,
                    MaxActiveTickets = defaultCapacity,
                    CreatedAtUtc = DateTime.UtcNow
                };
                dbContext.SupportProfiles.Add(profile);
            }

            var activeCount = workloads.GetValueOrDefault(user.Id, 0);
            if (activeCount < profile.MaxActiveTickets)
            {
                candidates.Add(new CandidateState
                {
                    User = user,
                    Profile = profile,
                    ActiveCount = activeCount,
                    MaxCapacity = profile.MaxActiveTickets,
                    LastAssignedAtUtc = profile.LastAssignedAtUtc
                });
            }
        }

        return candidates;
    }

    private static CandidateState? SelectBestCandidate(List<CandidateState> candidates, TicketCategory category)
    {
        return candidates
            .Where(c => c.ActiveCount < c.MaxCapacity)
            .OrderBy(c => c.ActiveCount)
            .ThenByDescending(c => c.Profile.SpecialtyCategory == category)
            .ThenBy(c => c.LastAssignedAtUtc ?? DateTime.MinValue)
            .ThenBy(c => c.User.Id)
            .FirstOrDefault();
    }

    private void ApplyAssignment(
        Ticket ticket,
        CandidateState chosen,
        int? previousAssignedUserId,
        bool isReassignment,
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

        chosen.Profile.LastAssignedAtUtc = nowUtc;
        chosen.Profile.UpdatedAtUtc = nowUtc;

        var reason = isReassignment
            ? $"Reassigned automatically to {chosen.User.FullName} ({newWorkload}/{chosen.MaxCapacity} active)."
            : $"Auto-assigned to {chosen.User.FullName} ({newWorkload}/{chosen.MaxCapacity} active).";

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
            Message = $"Ticket \"{ticket.Title}\" ({ticket.Priority} priority) has been assigned to you.",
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
            Message = $"Support capacity is full right now. Your ticket \"{ticket.Title}\" has been queued by priority.",
            CreatedAtUtc = nowUtc
        });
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
