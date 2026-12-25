IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = '__MigrationLogs' AND schema_id = SCHEMA_ID('dbo'))
CREATE TABLE [__MigrationLogs] (
    [Id] INT NOT NULL IDENTITY(1,1) CONSTRAINT [PK_SSO_MigrationLogs] PRIMARY KEY,
    [BatchId] NVARCHAR(64) NOT NULL,
    [ScriptType] NVARCHAR(32) NOT NULL,
    [ScriptName] NVARCHAR(260) NOT NULL,
    [Checksum] NVARCHAR(128) NOT NULL DEFAULT '',
    [Status] NVARCHAR(16) NOT NULL,
    [ElapsedMs] BIGINT NOT NULL DEFAULT 0,
    [Reason] NVARCHAR(4000) NULL,
    [Error] NVARCHAR(4000) NULL,
    [ExecutedAtUtc] NVARCHAR(64) NOT NULL
);
