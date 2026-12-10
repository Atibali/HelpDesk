using HelpDesk.Application.Common.Models;

namespace HelpDesk.Application.Features.Admin;

public interface IAdminService
{
    Task<ServiceResult<AdminDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<SystemConfigDto>> GetSystemConfigAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<SystemConfigDto>> UpdateSystemConfigAsync(
        UpdateSystemConfigRequest request,
        int adminUserId,
        CancellationToken cancellationToken = default);
}
