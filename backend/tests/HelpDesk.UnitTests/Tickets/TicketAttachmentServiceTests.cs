using System.Text;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Common.Options;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Constants;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using HelpDesk.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelpDesk.UnitTests.Tickets;

public sealed class TicketAttachmentServiceTests : IDisposable
{
    private readonly string _tempStorageDir = Path.Combine(Path.GetTempPath(), $"HelpDeskAttachTest_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempStorageDir))
        {
            Directory.Delete(_tempStorageDir, recursive: true);
        }
    }

    private (HelpDeskDbContext Db, TicketAttachmentService Service) CreateSut()
    {
        var dbOptions = new DbContextOptionsBuilder<HelpDeskDbContext>()
            .UseInMemoryDatabase($"AttachmentsTest_{Guid.NewGuid()}")
            .Options;

        var db = new HelpDeskDbContext(dbOptions);
        db.Roles.AddRange(
            new Role { Id = (int)UserRole.Employee, Name = nameof(UserRole.Employee), Description = "Employee" },
            new Role { Id = (int)UserRole.SupportTeam, Name = nameof(UserRole.SupportTeam), Description = "SupportTeam" },
            new Role { Id = (int)UserRole.ReportingHead, Name = nameof(UserRole.ReportingHead), Description = "ReportingHead" },
            new Role { Id = (int)UserRole.Admin, Name = nameof(UserRole.Admin), Description = "Admin" }
        );
        db.Departments.AddRange(
            new Department { Id = 1, Code = "IT", Name = "IT", IsActive = true },
            new Department { Id = 2, Code = "ENG", Name = "Engineering", IsActive = true, ReportingHeadId = 4 }
        );
        db.Users.AddRange(
            new User { Id = 1, EmployeeCode = "E1", FullName = "Owner Emp", Email = "owner@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 2, EmployeeCode = "E2", FullName = "Other Emp", Email = "other@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Employee, DepartmentId = 2, IsActive = true },
            new User { Id = 3, EmployeeCode = "S1", FullName = "Assigned Support", Email = "sup@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.SupportTeam, DepartmentId = 1, IsActive = true },
            new User { Id = 4, EmployeeCode = "H1", FullName = "Eng Head", Email = "head@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.ReportingHead, DepartmentId = 2, IsActive = true },
            new User { Id = 5, EmployeeCode = "A1", FullName = "Admin", Email = "admin@helpdesk.local", PasswordHash = "x", RoleId = (int)UserRole.Admin, DepartmentId = 1, IsActive = true }
        );
        db.SystemSettings.AddRange(
            new SystemSetting { Id = 1, SettingKey = SystemSettingKeys.MaxAttachmentSizeBytes, SettingValue = "1024" },
            new SystemSetting { Id = 2, SettingKey = SystemSettingKeys.AllowedAttachmentExtensions, SettingValue = ".png,.txt,.pdf" }
        );
        db.Tickets.Add(new Ticket
        {
            Id = 10,
            TicketNumber = "TKT-2026-01001",
            Title = "VPN disconnects",
            Description = "VPN drops every 5 minutes on Windows laptop.",
            Category = TicketCategory.Network,
            Priority = TicketPriority.High,
            Status = TicketStatus.Assigned,
            ReviewStatus = ReviewStatus.Approved,
            DepartmentId = 2,
            CreatedByUserId = 1,
            AssignedToUserId = 3
        });
        db.SaveChanges();

        var storage = new LocalFileStorageService(Options.Create(new StorageOptions
        {
            AttachmentsRootPath = _tempStorageDir,
            MaxFilesPerTicket = 2
        }));

        var sut = new TicketAttachmentService(db, storage, Options.Create(new StorageOptions
        {
            AttachmentsRootPath = _tempStorageDir,
            MaxFilesPerTicket = 2
        }));

        return (db, sut);
    }

    private static FileUploadInput MakeFile(string name, string content, string contentType = "text/plain")
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return new FileUploadInput(name, contentType, bytes.Length, () => new MemoryStream(bytes));
    }

    [Fact]
    public async Task UploadAndDownload_ByTicketCreator_SucceedsAndWritesAuditLog()
    {
        var (db, sut) = CreateSut();
        await using var _ = db;
        var owner = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var upload = await sut.UploadAttachmentsAsync(10, [MakeFile("diag.txt", "vpn-log-line")], owner);

        Assert.True(upload.Succeeded);
        Assert.Single(upload.Data!);
        Assert.Equal("diag.txt", upload.Data![0].OriginalFileName);
        Assert.Equal(1, await db.TicketAuditLogs.CountAsync(a => a.ActionType == AuditActionType.AttachmentAdded));

        var download = await sut.DownloadAttachmentAsync(10, upload.Data[0].Id, owner);
        Assert.True(download.Succeeded);
        await using var stream = download.Data!.Content;
        using var reader = new StreamReader(stream);
        Assert.Equal("vpn-log-line", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task Upload_DisallowedExtensionOrOversize_ReturnsValidationFailure()
    {
        var (db, sut) = CreateSut();
        await using var _ = db;
        var owner = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var badExt = await sut.UploadAttachmentsAsync(10, [MakeFile("script.exe", "mz")], owner);
        Assert.False(badExt.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, badExt.ErrorType);

        var tooBig = await sut.UploadAttachmentsAsync(10, [MakeFile("big.txt", new string('a', 2048))], owner);
        Assert.False(tooBig.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, tooBig.ErrorType);
    }

    [Fact]
    public async Task Upload_ExceedingMaxFilesPerTicket_Fails()
    {
        var (db, sut) = CreateSut();
        await using var _ = db;
        var owner = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var res = await sut.UploadAttachmentsAsync(10, [
            MakeFile("a.txt", "1"),
            MakeFile("b.txt", "2"),
            MakeFile("c.txt", "3")
        ], owner);

        Assert.False(res.Succeeded);
        Assert.Equal(ServiceErrorType.Validation, res.ErrorType);
    }

    [Fact]
    public async Task AccessChecks_OtherEmployeeDenied_ReportingHeadCanReadOnly()
    {
        var (db, sut) = CreateSut();
        await using var _ = db;
        var owner = new CurrentUserContext(1, nameof(UserRole.Employee), 2);
        var otherEmployee = new CurrentUserContext(2, nameof(UserRole.Employee), 2);
        var reportingHead = new CurrentUserContext(4, nameof(UserRole.ReportingHead), 2);

        await sut.UploadAttachmentsAsync(10, [MakeFile("log.txt", "data")], owner);

        var otherRead = await sut.GetAttachmentsAsync(10, otherEmployee);
        Assert.False(otherRead.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, otherRead.ErrorType);

        var headRead = await sut.GetAttachmentsAsync(10, reportingHead);
        Assert.True(headRead.Succeeded);
        Assert.Single(headRead.Data!);

        var headUpload = await sut.UploadAttachmentsAsync(10, [MakeFile("note.txt", "x")], reportingHead);
        Assert.False(headUpload.Succeeded);
        Assert.Equal(ServiceErrorType.Forbidden, headUpload.ErrorType);
    }

    [Fact]
    public async Task DeleteAttachment_ByUploader_RemovesRecordAndLogsAudit()
    {
        var (db, sut) = CreateSut();
        await using var _ = db;
        var owner = new CurrentUserContext(1, nameof(UserRole.Employee), 2);

        var uploaded = await sut.UploadAttachmentsAsync(10, [MakeFile("temp.txt", "hello")], owner);
        var attachmentId = uploaded.Data![0].Id;

        var deleted = await sut.DeleteAttachmentAsync(10, attachmentId, owner);
        Assert.True(deleted.Succeeded);
        Assert.Empty(await db.TicketAttachments.ToListAsync());
        Assert.Equal(1, await db.TicketAuditLogs.CountAsync(a => a.ActionType == AuditActionType.AttachmentRemoved));
    }
}
