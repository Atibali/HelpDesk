using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.ReportingHead;

public interface IReportingHeadService
{
    Task<ServiceResult<ReportingHeadDashboardDto>> GetDashboardAsync(
        CurrentUserContext currentUser,
        int? departmentId = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<ReportingHeadTicketDto>>> GetDepartmentTicketsAsync(
        CurrentUserContext currentUser,
        ReviewStatus? reviewStatus = null,
        TicketStatus? status = null,
        string? search = null,
        int? departmentId = null,
        CancellationToken cancellationToken = default);
}
