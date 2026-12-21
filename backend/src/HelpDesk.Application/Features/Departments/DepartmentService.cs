using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Application.Features.Departments;

public sealed class DepartmentService(IHelpDeskDbContext dbContext, IAppCache? appCache = null) : IDepartmentService
{
    public async Task<ServiceResult<IReadOnlyList<DepartmentDto>>> GetDepartmentsAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"{actor.UserId}:{actor.Role}:{actor.DepartmentId}:{actor.IsAdmin}:{actor.IsReportingHead}";
        if (appCache is not null)
            return await appCache.GetOrCreateAsync("lookups.departments", cacheKey, TimeSpan.FromMinutes(10), async () =>
                await LoadDepartmentsAsync(actor, cancellationToken));

        return await LoadDepartmentsAsync(actor, cancellationToken);
    }

    private async Task<ServiceResult<IReadOnlyList<DepartmentDto>>> LoadDepartmentsAsync(CurrentUserContext actor, CancellationToken cancellationToken)
    {
        var query = dbContext.Departments
            .AsNoTracking()
            .Include(d => d.ReportingHead)
            .AsQueryable();

        if (!actor.IsAdmin)
        {
            query = query.Where(d => d.IsActive);

            if (actor.IsReportingHead)
            {
                query = query.Where(d => d.ReportingHeadId == actor.UserId);
            }
        }

        var list = await query
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(
                d.Id,
                d.Code,
                d.Name,
                d.Description,
                d.ReportingHeadId,
                d.ReportingHead != null ? d.ReportingHead.FullName : null,
                d.IsActive,
                d.Users.Count))
            .ToListAsync(cancellationToken);

        return ServiceResult<IReadOnlyList<DepartmentDto>>.Ok(list);
    }

    public async Task<ServiceResult<DepartmentDto>> CreateDepartmentAsync(
        CreateDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();

        if (await dbContext.Departments.AnyAsync(d => d.Code.ToLower() == code.ToLower(), cancellationToken))
        {
            return ServiceResult<DepartmentDto>.Fail("A department with this code already exists.", ServiceErrorType.Conflict);
        }

        if (await dbContext.Departments.AnyAsync(d => d.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            return ServiceResult<DepartmentDto>.Fail("A department with this name already exists.", ServiceErrorType.Conflict);
        }

        if (request.ReportingHeadId.HasValue)
        {
            var headValid = await ValidateReportingHeadAsync(request.ReportingHeadId.Value, cancellationToken);
            if (!headValid.Succeeded)
            {
                return ServiceResult<DepartmentDto>.Fail(headValid.Message, headValid.ErrorType);
            }
        }

        var department = new Department
        {
            Code = code,
            Name = name,
            Description = request.Description?.Trim(),
            ReportingHeadId = request.ReportingHeadId,
            IsActive = request.IsActive,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Departments.Add(department);
        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("lookups.departments", "dashboards.admin", "dashboards.reporting", "support.overview");

        var created = await LoadDepartmentDtoAsync(department.Id, cancellationToken);
        return ServiceResult<DepartmentDto>.Ok(created!, "Department created successfully.");
    }

    public async Task<ServiceResult<DepartmentDto>> UpdateDepartmentAsync(
        int id,
        UpdateDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var department = await dbContext.Departments.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (department is null)
        {
            return ServiceResult<DepartmentDto>.Fail("Department not found.", ServiceErrorType.NotFound);
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();

        if (await dbContext.Departments.AnyAsync(d => d.Id != id && d.Code.ToLower() == code.ToLower(), cancellationToken))
        {
            return ServiceResult<DepartmentDto>.Fail("Another department with this code already exists.", ServiceErrorType.Conflict);
        }

        if (await dbContext.Departments.AnyAsync(d => d.Id != id && d.Name.ToLower() == name.ToLower(), cancellationToken))
        {
            return ServiceResult<DepartmentDto>.Fail("Another department with this name already exists.", ServiceErrorType.Conflict);
        }

        if (request.ReportingHeadId.HasValue)
        {
            var headValid = await ValidateReportingHeadAsync(request.ReportingHeadId.Value, cancellationToken);
            if (!headValid.Succeeded)
            {
                return ServiceResult<DepartmentDto>.Fail(headValid.Message, headValid.ErrorType);
            }
        }

        department.Code = code;
        department.Name = name;
        department.Description = request.Description?.Trim();
        department.ReportingHeadId = request.ReportingHeadId;
        department.IsActive = request.IsActive;
        department.UpdatedAtUtc = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        appCache?.Invalidate("lookups.departments", "dashboards.admin", "dashboards.reporting", "support.overview");

        var updated = await LoadDepartmentDtoAsync(department.Id, cancellationToken);
        return ServiceResult<DepartmentDto>.Ok(updated!, "Department updated successfully.");
    }

    private async Task<ServiceResult<bool>> ValidateReportingHeadAsync(int userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return ServiceResult<bool>.Fail("Selected Reporting Head user was not found or is inactive.");
        }

        if (user.RoleId != (int)UserRole.ReportingHead)
        {
            return ServiceResult<bool>.Fail("Selected user must have the ReportingHead role.");
        }

        return ServiceResult<bool>.Ok(true);
    }

    private async Task<DepartmentDto?> LoadDepartmentDtoAsync(int id, CancellationToken cancellationToken)
    {
        return await dbContext.Departments
            .AsNoTracking()
            .Include(d => d.ReportingHead)
            .Where(d => d.Id == id)
            .Select(d => new DepartmentDto(
                d.Id,
                d.Code,
                d.Name,
                d.Description,
                d.ReportingHeadId,
                d.ReportingHead != null ? d.ReportingHead.FullName : null,
                d.IsActive,
                d.Users.Count))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
