using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Support;

public interface ISupportEligibilityService
{
    Task<ServiceResult<SupportOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<SupportMemberStatusDto>> GetMyStatusAsync(int userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<SupportDashboardDto>> GetMyDashboardAsync(
        int userId,
        int page = 1,
        int pageSize = 10,
        TicketStatus? status = null,
        bool activeOnly = false,
        string? search = null,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<SupportAssignedTicketDto>>> GetMyAssignedTicketsAsync(int userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<SupportMemberStatusDto>> UpdateMyAvailabilityAsync(int userId, bool isAvailable, CancellationToken cancellationToken = default);
    Task<ServiceResult<SupportMemberStatusDto>> UpdateMemberConfigAsync(int userId, UpdateSupportMemberConfigRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<SupportCapacitySummaryDto>> UpdateCapacitySettingsAsync(UpdateSupportSettingsRequest request, int adminUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportMemberStatusDto>> GetEligibleCandidatesAsync(TicketCategory? category = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupportMemberStatusDto>> GetEligibleCandidatesAsync(TicketCategory? category, int? departmentId, CancellationToken cancellationToken = default);
}
