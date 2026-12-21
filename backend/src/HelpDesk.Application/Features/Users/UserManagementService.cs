using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Support;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Users;

public sealed class UserManagementService(
    IHelpDeskDbContext dbContext,
    IPasswordHasherService passwordHasher,
    ITicketAssignmentService? assignmentService = null,
    IAppCache? appCache = null) : IUserManagementService
{
    private void InvalidateCachedViews() => appCache?.Invalidate(
        "lookups.departments", "dashboards.admin", "dashboards.reporting", "support.overview", "support.dashboard", "support.queue");

    public async Task<ServiceResult<IReadOnlyList<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await dbContext.Roles
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new RoleDto(r.Id, r.Name, r.Description))
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<RoleDto>>.Ok(roles);
    }

    public async Task<ServiceResult<PagedResult<UserListItemDto>>> GetUsersAsync(
        UserFilterQuery filter,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsAdmin && !actor.IsReportingHead)
        {
            return ServiceResult<PagedResult<UserListItemDto>>.Fail(
                "You do not have permission to view users.",
                ServiceErrorType.Forbidden);
        }

        var query = dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .AsQueryable();

        // Reporting Heads are strictly scoped to users in their own department.
        if (actor.IsReportingHead)
        {
            if (!actor.DepartmentId.HasValue)
            {
                return ServiceResult<PagedResult<UserListItemDto>>.Ok(
                    new PagedResult<UserListItemDto>([], 0, NormalizePage(filter.Page), NormalizePageSize(filter.PageSize)));
            }

            query = query.Where(u => u.DepartmentId == actor.DepartmentId.Value);
        }
        else if (filter.DepartmentId.HasValue)
        {
            query = query.Where(u => u.DepartmentId == filter.DepartmentId.Value);
        }

        if (filter.RoleId.HasValue)
        {
            query = query.Where(u => u.RoleId == filter.RoleId.Value);
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == filter.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                u.EmployeeCode.ToLower().Contains(term));
        }

        var page = NormalizePage(filter.Page);
        var pageSize = NormalizePageSize(filter.PageSize);
        var totalCount = await query.CountAsync(cancellationToken);
        var userEntities = await query
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var users = userEntities.Select(MapToDto).ToList();

        return ServiceResult<PagedResult<UserListItemDto>>.Ok(
            new PagedResult<UserListItemDto>(users, totalCount, page, pageSize));
    }

    public async Task<ServiceResult<UserListItemDto>> GetUserByIdAsync(
        int id,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsAdmin && !actor.IsReportingHead)
        {
            return ServiceResult<UserListItemDto>.Fail("Access denied.", ServiceErrorType.Forbidden);
        }

        var userEntity = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (userEntity is null)
        {
            return ServiceResult<UserListItemDto>.Fail("User not found.", ServiceErrorType.NotFound);
        }

        var user = MapToDto(userEntity);

        if (actor.IsReportingHead && user.DepartmentId != actor.DepartmentId)
        {
            return ServiceResult<UserListItemDto>.Fail(
                "You can only view users within your assigned department.",
                ServiceErrorType.Forbidden);
        }

        return ServiceResult<UserListItemDto>.Ok(user);
    }

    public async Task<ServiceResult<UserListItemDto>> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var employeeCode = request.EmployeeCode.Trim().ToUpperInvariant();
        var email = request.Email.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();

        var validation = await ValidateRoleAndDepartmentAsync(request.RoleId, request.DepartmentId, cancellationToken);
        if (!validation.Succeeded)
        {
            return ServiceResult<UserListItemDto>.Fail(validation.Message, validation.ErrorType);
        }

        var duplicateEmail = await dbContext.Users
            .AnyAsync(u => u.Email.ToLower() == email, cancellationToken);
        if (duplicateEmail)
        {
            return ServiceResult<UserListItemDto>.Fail("A user with this email already exists.", ServiceErrorType.Conflict);
        }

        var duplicateCode = await dbContext.Users
            .AnyAsync(u => u.EmployeeCode.ToLower() == employeeCode.ToLower(), cancellationToken);
        if (duplicateCode)
        {
            return ServiceResult<UserListItemDto>.Fail("A user with this employee code already exists.", ServiceErrorType.Conflict);
        }

        if (request.SkillCategories is not null && request.SkillCategories.Any(c => !Enum.IsDefined(c)))
        {
            return ServiceResult<UserListItemDto>.Fail("One or more selected technical skills are invalid.");
        }

        var now = DateTime.UtcNow;
        var user = new User
        {
            EmployeeCode = employeeCode,
            FullName = fullName,
            Email = email,
            RoleId = request.RoleId,
            DepartmentId = request.DepartmentId,
            IsActive = request.IsActive,
            CreatedAtUtc = now
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        if (request.RoleId == (int)UserRole.SupportTeam)
        {
            var capacity = request.MaxActiveTickets ?? await GetDefaultSupportCapacityAsync(cancellationToken);
            var skills = (request.SkillCategories ?? [])
                .Distinct()
                .OrderBy(c => (int)c)
                .ToList();

            user.SupportProfile = new SupportProfile
            {
                IsAvailable = true,
                IsEligibleForAutoAssign = true,
                CanHandleCrossDepartment = request.CanHandleCrossDepartment ?? true,
                MaxActiveTickets = capacity,
                SpecialtyCategory = skills.Count > 0 ? skills[0] : null,
                CreatedAtUtc = now,
                Skills = skills.Select(c => new SupportMemberSkill { Category = c, CreatedAtUtc = now }).ToList()
            };
        }

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (request.IsActive && request.RoleId == (int)UserRole.SupportTeam && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var created = await LoadUserDtoAsync(user.Id, cancellationToken);
        return ServiceResult<UserListItemDto>.Ok(created!, "User created successfully.");
    }

    public async Task<ServiceResult<UserListItemDto>> UpdateUserAsync(
        int id,
        UpdateUserRequest request,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (request.SkillCategories is not null && request.SkillCategories.Any(c => !Enum.IsDefined(c)))
        {
            return ServiceResult<UserListItemDto>.Fail("One or more selected technical skills are invalid.");
        }

        var user = await dbContext.Users
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
        {
            return ServiceResult<UserListItemDto>.Fail("User not found.", ServiceErrorType.NotFound);
        }

        if (user.Id == actor.UserId)
        {
            if (!request.IsActive)
            {
                return ServiceResult<UserListItemDto>.Fail("You cannot deactivate your own account.");
            }

            if (request.RoleId != (int)UserRole.Admin)
            {
                return ServiceResult<UserListItemDto>.Fail("You cannot remove your own Admin role.");
            }
        }

        var validation = await ValidateRoleAndDepartmentAsync(request.RoleId, request.DepartmentId, cancellationToken);
        if (!validation.Succeeded)
        {
            return ServiceResult<UserListItemDto>.Fail(validation.Message, validation.ErrorType);
        }

        var employeeCode = request.EmployeeCode.Trim().ToUpperInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        var duplicateEmail = await dbContext.Users
            .AnyAsync(u => u.Id != id && u.Email.ToLower() == email, cancellationToken);
        if (duplicateEmail)
        {
            return ServiceResult<UserListItemDto>.Fail("Another user with this email already exists.", ServiceErrorType.Conflict);
        }

        var duplicateCode = await dbContext.Users
            .AnyAsync(u => u.Id != id && u.EmployeeCode.ToLower() == employeeCode.ToLower(), cancellationToken);
        if (duplicateCode)
        {
            return ServiceResult<UserListItemDto>.Fail("Another user with this employee code already exists.", ServiceErrorType.Conflict);
        }

        var now = DateTime.UtcNow;
        user.EmployeeCode = employeeCode;
        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.RoleId = request.RoleId;
        user.DepartmentId = request.DepartmentId;
        user.IsActive = request.IsActive;
        user.UpdatedAtUtc = now;

        if (request.RoleId == (int)UserRole.SupportTeam)
        {
            var requestedSkills = request.SkillCategories?
                .Distinct()
                .OrderBy(c => (int)c)
                .ToList();

            if (user.SupportProfile is null)
            {
                var capacity = request.MaxActiveTickets ?? await GetDefaultSupportCapacityAsync(cancellationToken);
                var initialSkills = requestedSkills ?? [];
                user.SupportProfile = new SupportProfile
                {
                    UserId = user.Id,
                    IsAvailable = true,
                    IsEligibleForAutoAssign = true,
                    CanHandleCrossDepartment = request.CanHandleCrossDepartment ?? true,
                    MaxActiveTickets = capacity,
                    SpecialtyCategory = initialSkills.Count > 0 ? initialSkills[0] : null,
                    CreatedAtUtc = now,
                    Skills = initialSkills.Select(c => new SupportMemberSkill { Category = c, CreatedAtUtc = now }).ToList()
                };
            }
            else
            {
                if (request.MaxActiveTickets.HasValue)
                {
                    user.SupportProfile.MaxActiveTickets = request.MaxActiveTickets.Value;
                }

                if (request.CanHandleCrossDepartment.HasValue)
                {
                    user.SupportProfile.CanHandleCrossDepartment = request.CanHandleCrossDepartment.Value;
                }

                if (requestedSkills is not null)
                {
                    var targetSet = requestedSkills.ToHashSet();
                    var toRemove = user.SupportProfile.Skills.Where(s => !targetSet.Contains(s.Category)).ToList();
                    foreach (var existing in toRemove)
                    {
                        user.SupportProfile.Skills.Remove(existing);
                        dbContext.SupportMemberSkills.Remove(existing);
                    }

                    var existingSet = user.SupportProfile.Skills.Select(s => s.Category).ToHashSet();
                    foreach (var cat in requestedSkills)
                    {
                        if (!existingSet.Contains(cat))
                        {
                            user.SupportProfile.Skills.Add(new SupportMemberSkill
                            {
                                SupportProfile = user.SupportProfile,
                                Category = cat,
                                CreatedAtUtc = now
                            });
                        }
                    }

                    user.SupportProfile.SpecialtyCategory = requestedSkills.Count > 0 ? requestedSkills[0] : null;
                }

                user.SupportProfile.UpdatedAtUtc = now;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (request.IsActive && request.RoleId == (int)UserRole.SupportTeam && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var updated = await LoadUserDtoAsync(user.Id, cancellationToken);
        return ServiceResult<UserListItemDto>.Ok(updated!, "User updated successfully.");
    }

    public async Task<ServiceResult<UserListItemDto>> UpdateUserStatusAsync(
        int id,
        bool isActive,
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (id == actor.UserId && !isActive)
        {
            return ServiceResult<UserListItemDto>.Fail("You cannot deactivate your own account.");
        }

        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<UserListItemDto>.Fail("User not found.", ServiceErrorType.NotFound);
        }

        user.IsActive = isActive;
        user.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        if (isActive && user.RoleId == (int)UserRole.SupportTeam && assignmentService is not null)
        {
            await assignmentService.ProcessWaitingQueueAsync(cancellationToken);
        }

        var updated = await LoadUserDtoAsync(user.Id, cancellationToken);
        var message = isActive ? "User activated." : "User deactivated.";
        return ServiceResult<UserListItemDto>.Ok(updated!, message);
    }

    public async Task<ServiceResult<object?>> ResetPasswordAsync(
        int id,
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return ServiceResult<object?>.Fail("User not found.", ServiceErrorType.NotFound);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCachedViews();

        return ServiceResult<object?>.Ok(null, "Password reset successfully.");
    }

    private async Task<ServiceResult<bool>> ValidateRoleAndDepartmentAsync(
        int roleId,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var roleExists = await dbContext.Roles.AnyAsync(r => r.Id == roleId, cancellationToken);
        if (!roleExists)
        {
            return ServiceResult<bool>.Fail("Selected role does not exist.");
        }

        if (departmentId.HasValue)
        {
            var deptExists = await dbContext.Departments.AnyAsync(d => d.Id == departmentId.Value && d.IsActive, cancellationToken);
            if (!deptExists)
            {
                return ServiceResult<bool>.Fail("Selected department does not exist or is inactive.");
            }
        }
        else if (roleId != (int)UserRole.Admin)
        {
            return ServiceResult<bool>.Fail("Department is required for non-Admin users.");
        }

        return ServiceResult<bool>.Ok(true);
    }

    private async Task<int> GetDefaultSupportCapacityAsync(CancellationToken cancellationToken)
    {
        var setting = await dbContext.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SettingKey == SystemSettingKeys.DefaultSupportCapacity, cancellationToken);

        return int.TryParse(setting?.SettingValue, out var parsed) && parsed >= 1 ? parsed : 3;
    }

    private async Task<UserListItemDto?> LoadUserDtoAsync(int id, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .Include(u => u.SupportProfile!)
                .ThenInclude(sp => sp.Skills)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

        return user is null ? null : MapToDto(user);
    }

    private static int NormalizePage(int page) => page < 1 ? 1 : page;

    private static int NormalizePageSize(int pageSize) => pageSize is >= 1 and <= 100 ? pageSize : 10;

    private static UserListItemDto MapToDto(User u)
    {
        var skills = u.SupportProfile?.GetEffectiveSkills().Select(s => s.ToString()).ToList();

        return new UserListItemDto(
            u.Id,
            u.EmployeeCode,
            u.FullName,
            u.Email,
            u.RoleId,
            u.Role.Name,
            u.DepartmentId,
            u.Department?.Name,
            u.IsActive,
            u.LastLoginAtUtc,
            u.CreatedAtUtc,
            u.SupportProfile?.MaxActiveTickets,
            u.SupportProfile?.IsAvailable,
            skills,
            u.SupportProfile?.CanHandleCrossDepartment);
    }
}
