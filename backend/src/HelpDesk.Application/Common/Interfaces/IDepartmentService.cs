using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Departments;

namespace HelpDesk.Application.Common.Interfaces;

public interface IDepartmentService
{
    Task<ServiceResult<IReadOnlyList<DepartmentDto>>> GetDepartmentsAsync(CurrentUserContext actor, CancellationToken cancellationToken = default);
    Task<ServiceResult<DepartmentDto>> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<DepartmentDto>> UpdateDepartmentAsync(int id, UpdateDepartmentRequest request, CancellationToken cancellationToken = default);
}
