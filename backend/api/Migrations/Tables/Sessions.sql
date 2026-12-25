IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Sessions' AND schema_id = SCHEMA_ID('dbo'))
CREATE TABLE [Sessions] (
    [TokenHash] NVARCHAR(64) NOT NULL CONSTRAINT [PK_SSO_Sessions] PRIMARY KEY,
    [Email] NVARCHAR(320) NOT NULL,
    [CreatedAtUtc] DATETIME2 NOT NULL,
    [ExpiresAtUtc] DATETIME2 NOT NULL,
    [RevokedAtUtc] DATETIME2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SSO_Sessions_Expires' AND object_id = OBJECT_ID('dbo.Sessions'))
CREATE INDEX [IX_SSO_Sessions_Expires] ON [Sessions] ([ExpiresAtUtc]);
