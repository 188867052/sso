IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Tickets' AND schema_id = SCHEMA_ID('dbo'))
CREATE TABLE [Tickets] (
    [Ticket] NVARCHAR(128) NOT NULL CONSTRAINT [PK_SSO_Tickets] PRIMARY KEY,
    [ClientId] NVARCHAR(64) NOT NULL,
    [Email] NVARCHAR(320) NOT NULL,
    [DisplayName] NVARCHAR(120) NOT NULL,
    [RedirectUri] NVARCHAR(2000) NOT NULL,
    [CreatedAtUtc] DATETIME2 NOT NULL,
    [ExpiresAtUtc] DATETIME2 NOT NULL,
    [ConsumedAtUtc] DATETIME2 NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SSO_Tickets_Expires' AND object_id = OBJECT_ID('dbo.Tickets'))
CREATE INDEX [IX_SSO_Tickets_Expires] ON [Tickets] ([ExpiresAtUtc]);
