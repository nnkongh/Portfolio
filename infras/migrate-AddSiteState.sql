BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115145832_AddSiteState'
)
BEGIN
    CREATE TABLE [SiteStates] (
        [Id] int NOT NULL,
        [LastUpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SiteStates] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115145832_AddSiteState'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115145832_AddSiteState', N'8.0.33');
END;
GO

COMMIT;
GO

