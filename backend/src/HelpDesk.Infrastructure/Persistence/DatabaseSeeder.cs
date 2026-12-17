using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HelpDesk.Infrastructure.Persistence;

/// <summary>
/// Idempotently seeds baseline development accounts for all four roles so authentication can be verified end-to-end.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task SeedDevelopmentUsersAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<HelpDeskDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();

        var existingEmails = await dbContext.Users
            .Select(u => u.Email.ToLower())
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(existingEmails, StringComparer.OrdinalIgnoreCase);

        var departments = await dbContext.Departments
            .ToDictionaryAsync(d => d.Code, d => d, cancellationToken);

        var seedSpecs = new[]
        {
            new
            {
                EmployeeCode = "EMP-0001",
                FullName = "System Administrator",
                Email = "admin@helpdesk.local",
                RoleId = (int)UserRole.Admin,
                DepartmentCode = "IT",
                Password = "Password123!"
            },
            new
            {
                EmployeeCode = "EMP-0002",
                FullName = "Alex Support",
                Email = "support1@helpdesk.local",
                RoleId = (int)UserRole.SupportTeam,
                DepartmentCode = "IT",
                Password = "Password123!"
            },
            new
            {
                EmployeeCode = "EMP-0003",
                FullName = "Morgan Head",
                Email = "head.eng@helpdesk.local",
                RoleId = (int)UserRole.ReportingHead,
                DepartmentCode = "ENG",
                Password = "Password123!"
            },
            new
            {
                EmployeeCode = "EMP-0004",
                FullName = "Jamie Employee",
                Email = "employee1@helpdesk.local",
                RoleId = (int)UserRole.Employee,
                DepartmentCode = "ENG",
                Password = "Password123!"
            }
        };

        var createdUsers = new List<User>();
        foreach (var spec in seedSpecs)
        {
            if (existingSet.Contains(spec.Email))
            {
                continue;
            }

            departments.TryGetValue(spec.DepartmentCode, out var dept);

            var user = new User
            {
                EmployeeCode = spec.EmployeeCode,
                FullName = spec.FullName,
                Email = spec.Email,
                RoleId = spec.RoleId,
                DepartmentId = dept?.Id,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            user.PasswordHash = passwordHasher.HashPassword(user, spec.Password);

            dbContext.Users.Add(user);
            createdUsers.Add(user);
        }

        if (createdUsers.Count == 0)
        {
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // Ensure seeded support user has a SupportProfile with technical skills and ENG department points to ReportingHead.
        var supportUser = createdUsers.FirstOrDefault(u => u.RoleId == (int)UserRole.SupportTeam);
        if (supportUser is not null && !await dbContext.SupportProfiles.AnyAsync(sp => sp.UserId == supportUser.Id, cancellationToken))
        {
            var now = DateTime.UtcNow;
            dbContext.SupportProfiles.Add(new SupportProfile
            {
                UserId = supportUser.Id,
                IsAvailable = true,
                IsEligibleForAutoAssign = true,
                CanHandleCrossDepartment = true,
                MaxActiveTickets = 3,
                SpecialtyCategory = TicketCategory.Hardware,
                CreatedAtUtc = now,
                Skills = Enum.GetValues<TicketCategory>()
                    .Select(cat => new SupportMemberSkill
                    {
                        Category = cat,
                        CreatedAtUtc = now
                    })
                    .ToList()
            });
        }

        var headUser = createdUsers.FirstOrDefault(u => u.RoleId == (int)UserRole.ReportingHead);
        if (headUser is not null && departments.TryGetValue("ENG", out var engDept) && engDept.ReportingHeadId is null)
        {
            engDept.ReportingHeadId = headUser.Id;
            engDept.UpdatedAtUtc = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
