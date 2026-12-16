IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE SEQUENCE [dbo].[TicketNumberSeq] AS int START WITH 1001 INCREMENT BY 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] int NOT NULL,
        [Name] nvarchar(50) NOT NULL,
        [Description] nvarchar(250) NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [Departments] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(500) NULL,
        [ReportingHeadId] int NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UpdatedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_Departments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [EmployeeCode] nvarchar(30) NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [RoleId] int NOT NULL,
        [DepartmentId] int NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [LastLoginAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UpdatedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Users_Departments_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [Departments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Users_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [SupportProfiles] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [IsAvailable] bit NOT NULL DEFAULT CAST(1 AS bit),
        [IsEligibleForAutoAssign] bit NOT NULL DEFAULT CAST(1 AS bit),
        [MaxActiveTickets] int NOT NULL DEFAULT 3,
        [SpecialtyCategory] nvarchar(30) NULL,
        [LastAssignedAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UpdatedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_SupportProfiles] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SupportProfiles_MaxActiveTickets] CHECK ([MaxActiveTickets] >= 1),
        CONSTRAINT [FK_SupportProfiles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [SystemSettings] (
        [Id] int NOT NULL IDENTITY,
        [SettingKey] nvarchar(100) NOT NULL,
        [SettingValue] nvarchar(500) NOT NULL,
        [Description] nvarchar(500) NULL,
        [UpdatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_SystemSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SystemSettings_Users_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [Tickets] (
        [Id] int NOT NULL IDENTITY,
        [TicketNumber] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(4000) NOT NULL,
        [Category] nvarchar(30) NOT NULL,
        [Priority] int NOT NULL,
        [Status] nvarchar(30) NOT NULL DEFAULT N'Open',
        [DepartmentId] int NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [AssignedToUserId] int NULL,
        [AssignedAtUtc] datetime2 NULL,
        [IsQueuedForAssignment] bit NOT NULL DEFAULT CAST(0 AS bit),
        [QueuedAtUtc] datetime2 NULL,
        [ResolutionNotes] nvarchar(2000) NULL,
        [ResolvedByUserId] int NULL,
        [ResolvedAtUtc] datetime2 NULL,
        [ClosedByUserId] int NULL,
        [ClosedAtUtc] datetime2 NULL,
        [ReopenedAtUtc] datetime2 NULL,
        [ReopenCount] int NOT NULL DEFAULT 0,
        [ReviewStatus] nvarchar(30) NOT NULL DEFAULT N'Pending',
        [ReviewedByUserId] int NULL,
        [ReviewedAtUtc] datetime2 NULL,
        [ReviewRemarks] nvarchar(1000) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UpdatedAtUtc] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Tickets] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Tickets_PriorityRange] CHECK ([Priority] BETWEEN 1 AND 4),
        CONSTRAINT [CK_Tickets_ReopenCount] CHECK ([ReopenCount] >= 0),
        CONSTRAINT [FK_Tickets_Departments_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [Departments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Tickets_Users_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Tickets_Users_ClosedByUserId] FOREIGN KEY ([ClosedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Tickets_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Tickets_Users_ResolvedByUserId] FOREIGN KEY ([ResolvedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Tickets_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] int NOT NULL IDENTITY,
        [RecipientUserId] int NOT NULL,
        [TicketId] int NULL,
        [EventType] nvarchar(40) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Message] nvarchar(1000) NOT NULL,
        [IsRead] bit NOT NULL DEFAULT CAST(0 AS bit),
        [ReadAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notifications_Tickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [Tickets] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Notifications_Users_RecipientUserId] FOREIGN KEY ([RecipientUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [TicketAssignmentLogs] (
        [Id] int NOT NULL IDENTITY,
        [TicketId] int NOT NULL,
        [AssignedToUserId] int NULL,
        [PreviousAssignedToUserId] int NULL,
        [EventType] nvarchar(30) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [SupportWorkloadAtTime] int NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_TicketAssignmentLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TicketAssignmentLogs_Tickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [Tickets] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TicketAssignmentLogs_Users_AssignedToUserId] FOREIGN KEY ([AssignedToUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TicketAssignmentLogs_Users_PreviousAssignedToUserId] FOREIGN KEY ([PreviousAssignedToUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [TicketAttachments] (
        [Id] int NOT NULL IDENTITY,
        [TicketId] int NOT NULL,
        [UploadedByUserId] int NOT NULL,
        [OriginalFileName] nvarchar(255) NOT NULL,
        [StoredFileName] nvarchar(255) NOT NULL,
        [StoragePath] nvarchar(500) NOT NULL,
        [ContentType] nvarchar(150) NOT NULL,
        [FileSizeBytes] bigint NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_TicketAttachments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TicketAttachments_FileSizeBytes] CHECK ([FileSizeBytes] > 0),
        CONSTRAINT [FK_TicketAttachments_Tickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [Tickets] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TicketAttachments_Users_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [TicketAuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [TicketId] int NOT NULL,
        [TicketNumber] nvarchar(30) NOT NULL,
        [ActorUserId] int NULL,
        [ActorName] nvarchar(150) NOT NULL,
        [ActorRole] nvarchar(30) NULL,
        [ActionType] nvarchar(40) NOT NULL,
        [FieldName] nvarchar(100) NULL,
        [OldValue] nvarchar(1000) NULL,
        [NewValue] nvarchar(1000) NULL,
        [Notes] nvarchar(2000) NULL,
        [IsRestricted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        CONSTRAINT [PK_TicketAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TicketAuditLogs_Tickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [Tickets] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TicketAuditLogs_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE TABLE [TicketComments] (
        [Id] int NOT NULL IDENTITY,
        [TicketId] int NOT NULL,
        [AuthorUserId] int NOT NULL,
        [CommentText] nvarchar(2000) NOT NULL,
        [IsInternalNote] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (GETUTCDATE()),
        [UpdatedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_TicketComments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TicketComments_Tickets_TicketId] FOREIGN KEY ([TicketId]) REFERENCES [Tickets] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TicketComments_Users_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAtUtc', N'Description', N'IsActive', N'Name', N'ReportingHeadId', N'UpdatedAtUtc') AND [object_id] = OBJECT_ID(N'[Departments]'))
        SET IDENTITY_INSERT [Departments] ON;
    EXEC(N'INSERT INTO [Departments] ([Id], [Code], [CreatedAtUtc], [Description], [IsActive], [Name], [ReportingHeadId], [UpdatedAtUtc])
    VALUES (1, N''IT'', ''2026-11-27T00:00:00.0000000Z'', N''IT infrastructure, support operations, and enterprise systems.'', CAST(1 AS bit), N''Information Technology'', NULL, NULL),
    (2, N''ENG'', ''2026-11-27T00:00:00.0000000Z'', N''Software engineering and product development teams.'', CAST(1 AS bit), N''Engineering'', NULL, NULL),
    (3, N''HR'', ''2026-11-27T00:00:00.0000000Z'', N''People operations, onboarding, and employee services.'', CAST(1 AS bit), N''Human Resources'', NULL, NULL),
    (4, N''FIN'', ''2026-11-27T00:00:00.0000000Z'', N''Accounting, payroll, and corporate finance.'', CAST(1 AS bit), N''Finance'', NULL, NULL),
    (5, N''OPS'', ''2026-11-27T00:00:00.0000000Z'', N''Business operations, facilities, and logistics.'', CAST(1 AS bit), N''Operations'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'CreatedAtUtc', N'Description', N'IsActive', N'Name', N'ReportingHeadId', N'UpdatedAtUtc') AND [object_id] = OBJECT_ID(N'[Departments]'))
        SET IDENTITY_INSERT [Departments] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] ON;
    EXEC(N'INSERT INTO [Roles] ([Id], [Description], [Name])
    VALUES (1, N''Raises IT issues and tracks permitted department or own tickets.'', N''Employee''),
    (2, N''Works on auto-assigned tickets and updates status and resolution notes.'', N''SupportTeam''),
    (3, N''Reviews team and department tickets and performs approval actions.'', N''ReportingHead''),
    (4, N''System-wide access to manage users, settings, capacity, and all tickets.'', N''Admin'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'SettingKey', N'SettingValue', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[SystemSettings]'))
        SET IDENTITY_INSERT [SystemSettings] ON;
    EXEC(N'INSERT INTO [SystemSettings] ([Id], [Description], [SettingKey], [SettingValue], [UpdatedAtUtc], [UpdatedByUserId])
    VALUES (1, N''Default maximum concurrent active tickets assigned to each support member.'', N''DefaultSupportCapacity'', N''3'', ''2026-11-27T00:00:00.0000000Z'', NULL),
    (2, N''Enables automatic ticket assignment based on availability, capacity, and priority.'', N''AutoAssignmentEnabled'', N''true'', ''2026-11-27T00:00:00.0000000Z'', NULL),
    (3, N''Maximum allowed attachment file size in bytes (10 MB).'', N''MaxAttachmentSizeBytes'', N''10485760'', ''2026-11-27T00:00:00.0000000Z'', NULL),
    (4, N''Comma-separated list of permitted attachment file extensions.'', N''AllowedAttachmentExtensions'', N''.pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx'', ''2026-11-27T00:00:00.0000000Z'', NULL),
    (5, N''Prefix used when generating human-readable ticket numbers.'', N''TicketNumberPrefix'', N''TKT'', ''2026-11-27T00:00:00.0000000Z'', NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'SettingKey', N'SettingValue', N'UpdatedAtUtc', N'UpdatedByUserId') AND [object_id] = OBJECT_ID(N'[SystemSettings]'))
        SET IDENTITY_INSERT [SystemSettings] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Departments_Code] ON [Departments] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Departments_Name] ON [Departments] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Departments_ReportingHeadId] ON [Departments] ([ReportingHeadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Notifications_RecipientUserId_IsRead_CreatedAtUtc] ON [Notifications] ([RecipientUserId], [IsRead], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Notifications_TicketId] ON [Notifications] ([TicketId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_SupportProfiles_IsAvailable_IsEligibleForAutoAssign] ON [SupportProfiles] ([IsAvailable], [IsEligibleForAutoAssign]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SupportProfiles_UserId] ON [SupportProfiles] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SystemSettings_SettingKey] ON [SystemSettings] ([SettingKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_SystemSettings_UpdatedByUserId] ON [SystemSettings] ([UpdatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAssignmentLogs_AssignedToUserId] ON [TicketAssignmentLogs] ([AssignedToUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAssignmentLogs_PreviousAssignedToUserId] ON [TicketAssignmentLogs] ([PreviousAssignedToUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAssignmentLogs_TicketId_CreatedAtUtc] ON [TicketAssignmentLogs] ([TicketId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAttachments_TicketId] ON [TicketAttachments] ([TicketId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAttachments_UploadedByUserId] ON [TicketAttachments] ([UploadedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAuditLogs_ActionType] ON [TicketAuditLogs] ([ActionType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAuditLogs_ActorUserId] ON [TicketAuditLogs] ([ActorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAuditLogs_TicketId_CreatedAtUtc] ON [TicketAuditLogs] ([TicketId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketAuditLogs_TicketNumber] ON [TicketAuditLogs] ([TicketNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketComments_AuthorUserId] ON [TicketComments] ([AuthorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_TicketComments_TicketId_CreatedAtUtc] ON [TicketComments] ([TicketId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_AssignedToUserId_Status] ON [Tickets] ([AssignedToUserId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_ClosedByUserId] ON [Tickets] ([ClosedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_CreatedByUserId] ON [Tickets] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_DepartmentId_Status] ON [Tickets] ([DepartmentId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_IsQueuedForAssignment_Priority_QueuedAtUtc] ON [Tickets] ([IsQueuedForAssignment], [Priority], [QueuedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_ResolvedByUserId] ON [Tickets] ([ResolvedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_ReviewedByUserId] ON [Tickets] ([ReviewedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Tickets_Status_Priority_CreatedAtUtc] ON [Tickets] ([Status], [Priority], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tickets_TicketNumber] ON [Tickets] ([TicketNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Users_DepartmentId] ON [Users] ([DepartmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_EmployeeCode] ON [Users] ([EmployeeCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    CREATE INDEX [IX_Users_RoleId_IsActive] ON [Users] ([RoleId], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    ALTER TABLE [Departments] ADD CONSTRAINT [FK_Departments_Users_ReportingHeadId] FOREIGN KEY ([ReportingHeadId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128044629_InitialFullSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128044629_InitialFullSchema', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216070143_AddTicketApprovalScopeIndex'
)
BEGIN
    CREATE INDEX [IX_Tickets_DepartmentId_ReviewStatus_Status] ON [Tickets] ([DepartmentId], [ReviewStatus], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216070143_AddTicketApprovalScopeIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216070143_AddTicketApprovalScopeIndex', N'10.0.15');
END;

COMMIT;
GO

