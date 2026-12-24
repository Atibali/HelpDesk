using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Options;
using HelpDesk.Application.Common.Services;
using HelpDesk.Application.Features.Admin;
using HelpDesk.Application.Features.Auth;
using HelpDesk.Application.Features.Departments;
using HelpDesk.Application.Features.Notifications;
using HelpDesk.Application.Features.ReportingHead;
using HelpDesk.Application.Features.Support;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Application.Features.Users;
using HelpDesk.Infrastructure.Features.Admin;
using HelpDesk.Infrastructure.Features.Notifications;
using HelpDesk.Infrastructure.Features.ReportingHead;
using HelpDesk.Infrastructure.Features.Tickets;
using HelpDesk.Infrastructure.Persistence;
using HelpDesk.Infrastructure.Security;
using HelpDesk.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HelpDesk.Infrastructure;

/// <summary>
/// Registers persistence, security, and application services into the dependency injection container.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<HelpDeskDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(HelpDeskDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
            });
        });

        services.AddMemoryCache();
        services.AddSingleton<IAppCache, MemoryAppCache>();

        services.AddScoped<IHelpDeskDbContext>(provider => provider.GetRequiredService<HelpDeskDbContext>());

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<ISecurityMonitor, InMemorySecurityMonitor>();
        services.AddSingleton<Microsoft.AspNetCore.Authentication.Cookies.ITicketStore, SqlAuthenticationTicketStore>();
        services.AddHostedService<ExpiredAuthenticationSessionCleanupService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<ITicketNumberGenerator, SqlTicketNumberGenerator>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ITicketAttachmentService, TicketAttachmentService>();
        services.AddScoped<ISupportEligibilityService, SupportEligibilityService>();
        services.AddScoped<ITicketAssignmentService, TicketAssignmentService>();
        services.AddScoped<IReportingHeadService, ReportingHeadService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<INotificationService, NotificationService>();
        
        return services;
    }
}
