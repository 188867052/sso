IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Users' AND schema_id = SCHEMA_ID('dbo'))
CREATE TABLE [Users] (
    [Id] INT NOT NULL IDENTITY(1,1) CONSTRAINT [PK_SSO_Users] PRIMARY KEY,
    [Email] NVARCHAR(320) NOT NULL,
    [DisplayName] NVARCHAR(120) NOT NULL,
    [PasswordHash] NVARCHAR(256) NOT NULL,
    [IsAdmin] BIT NOT NULL DEFAULT 0,
    [CreatedAtUtc] DATETIME2 NOT NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SSO_Users_Email' AND object_id = OBJECT_ID('dbo.Users'))
CREATE UNIQUE INDEX [IX_SSO_Users_Email] ON [Users] ([Email]);
