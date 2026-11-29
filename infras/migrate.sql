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
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE TABLE [PersonalProfiles] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(200) NOT NULL,
        [Title] nvarchar(200) NULL,
        [Bio] nvarchar(2000) NULL,
        [Email] nvarchar(200) NULL,
        [Phone] nvarchar(50) NULL,
        [AvatarBlobName] nvarchar(500) NULL,
        [CoverBlobName] nvarchar(500) NULL,
        [Skills] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_PersonalProfiles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE TABLE [Videos] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(300) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [BlobName] nvarchar(500) NOT NULL,
        [ThumbnailBlobName] nvarchar(500) NULL,
        [OriginalFileName] nvarchar(255) NULL,
        [ContentType] nvarchar(100) NULL,
        [SizeBytes] bigint NOT NULL,
        [Duration] time NULL,
        [Category] nvarchar(100) NULL,
        [Tags] nvarchar(500) NULL,
        [IsFeatured] bit NOT NULL,
        [ViewCount] int NOT NULL,
        [Status] int NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_Videos] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE TABLE [SocialLinks] (
        [Id] int NOT NULL IDENTITY,
        [PersonalProfileId] int NOT NULL,
        [Platform] nvarchar(100) NOT NULL,
        [Url] nvarchar(500) NOT NULL,
        [Icon] nvarchar(50) NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_SocialLinks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SocialLinks_PersonalProfiles_PersonalProfileId] FOREIGN KEY ([PersonalProfileId]) REFERENCES [PersonalProfiles] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SocialLinks_PersonalProfileId_DisplayOrder] ON [SocialLinks] ([PersonalProfileId], [DisplayOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Videos_BlobName] ON [Videos] ([BlobName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Videos_Category] ON [Videos] ([Category]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Videos_Status_IsDeleted_IsFeatured_CreatedAt] ON [Videos] ([Status], [IsDeleted], [IsFeatured], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106095020_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261106095020_InitialCreate', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108154835_AddVideoYouTubeUrl'
)
BEGIN
    ALTER TABLE [Videos] ADD [YouTubeUrl] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261108154835_AddVideoYouTubeUrl'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261108154835_AddVideoYouTubeUrl', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112063000_AddVideoGenreAndProductionPeriod'
)
BEGIN
    ALTER TABLE [Videos] ADD [Genre] nvarchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112063000_AddVideoGenreAndProductionPeriod'
)
BEGIN
    ALTER TABLE [Videos] ADD [ProductionPeriod] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112063000_AddVideoGenreAndProductionPeriod'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112063000_AddVideoGenreAndProductionPeriod', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112090000_AddVideoCreditsPreviewAndImages'
)
BEGIN
    ALTER TABLE [Videos] ADD [Credits] nvarchar(2000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112090000_AddVideoCreditsPreviewAndImages'
)
BEGIN
    ALTER TABLE [Videos] ADD [PreviewStartSeconds] float NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112090000_AddVideoCreditsPreviewAndImages'
)
BEGIN
    CREATE TABLE [VideoImages] (
        [Id] int NOT NULL IDENTITY,
        [VideoId] int NOT NULL,
        [BlobName] nvarchar(500) NOT NULL,
        [Caption] nvarchar(200) NULL,
        [DisplayOrder] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_VideoImages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VideoImages_Videos_VideoId] FOREIGN KEY ([VideoId]) REFERENCES [Videos] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112090000_AddVideoCreditsPreviewAndImages'
)
BEGIN
    CREATE INDEX [IX_VideoImages_VideoId_DisplayOrder] ON [VideoImages] ([VideoId], [DisplayOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112090000_AddVideoCreditsPreviewAndImages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112090000_AddVideoCreditsPreviewAndImages', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112110000_AddVideoProjectTypeAndClient'
)
BEGIN
    ALTER TABLE [Videos] ADD [ProjectType] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112110000_AddVideoProjectTypeAndClient'
)
BEGIN
    ALTER TABLE [Videos] ADD [Client] nvarchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112110000_AddVideoProjectTypeAndClient'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112110000_AddVideoProjectTypeAndClient', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112135512_AddProfileContactVisibility'
)
BEGIN
    ALTER TABLE [PersonalProfiles] ADD [ShowEmail] bit NOT NULL DEFAULT CAST(1 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112135512_AddProfileContactVisibility'
)
BEGIN
    ALTER TABLE [PersonalProfiles] ADD [ShowPhone] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112135512_AddProfileContactVisibility'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112135512_AddProfileContactVisibility', N'8.0.33');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112140000_AddUpcomingProjects'
)
BEGIN
    CREATE TABLE [UpcomingProjects] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(300) NOT NULL,
        [ProjectType] nvarchar(100) NULL,
        [Role] nvarchar(100) NULL,
        [Expected] nvarchar(100) NULL,
        [Description] nvarchar(4000) NULL,
        [Credits] nvarchar(2000) NULL,
        [CoverBlobName] nvarchar(500) NULL,
        [PdfBlobName] nvarchar(500) NULL,
        [PdfFileName] nvarchar(255) NULL,
        [PdfSizeBytes] bigint NOT NULL,
        [DisplayOrder] int NOT NULL,
        [IsPublished] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_UpcomingProjects] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112140000_AddUpcomingProjects'
)
BEGIN
    CREATE INDEX [IX_UpcomingProjects_IsPublished_DisplayOrder] ON [UpcomingProjects] ([IsPublished], [DisplayOrder]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261112140000_AddUpcomingProjects'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261112140000_AddUpcomingProjects', N'8.0.33');
END;
GO

COMMIT;
GO

