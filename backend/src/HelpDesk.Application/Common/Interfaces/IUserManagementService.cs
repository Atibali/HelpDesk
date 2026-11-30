using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Users;

namespace HelpDesk.Application.Common.Interfaces;

public interface IUserManagementService
{
    Task<ServiceResult<IReadOnlyList<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<UserListItemDto>>> GetUsersAsync(UserFilterQuery filter, CurrentUserContext actor, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> GetUserByIdAsync(int id, CurrentUserContext actor, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> UpdateUserAsync(int id, UpdateUserRequest request, CurrentUserContext actor, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserListItemDto>> UpdateUserStatusAsync(int id, bool isActive, CurrentUserContext actor, CancellationToken cancellationToken = default);
    Task<ServiceResult<object?>> ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken cancellationToken = default);
}
