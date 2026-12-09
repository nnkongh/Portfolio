BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129150740_AddVideoPreview'
)
BEGIN
    ALTER TABLE [Videos] ADD [PreviewBlobName] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129150740_AddVideoPreview'
)
BEGIN
    ALTER TABLE [Videos] ADD [PreviewError] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129150740_AddVideoPreview'
)
BEGIN
    ALTER TABLE [Videos] ADD [PreviewStatus] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129150740_AddVideoPreview'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129150740_AddVideoPreview', N'8.0.33');
END;
GO

COMMIT;
GO

