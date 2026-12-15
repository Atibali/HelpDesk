using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.ReportingHead;

public interface IReportingHeadService
{
    Task<ServiceResult<ReportingHeadDashboardDto>> GetDashboardAsync(
        CurrentUserContext currentUser,
        int? departmentId = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResult<ReportingHeadTicketDto>>> GetDepartmentTicketsAsync(
        CurrentUserContext currentUser,
        ReviewStatus? reviewStatus = null,
        TicketStatus? status = null,
        string? search = null,
        int? departmentId = null,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default);
}
