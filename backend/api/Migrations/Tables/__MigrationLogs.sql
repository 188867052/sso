CREATE TABLE IF NOT EXISTS [__MigrationLogs] (
    [Id] INTEGER NOT NULL CONSTRAINT [PK_SSO_MigrationLogs] PRIMARY KEY AUTOINCREMENT,
    [BatchId] TEXT NOT NULL,
    [ScriptType] TEXT NOT NULL,
    [ScriptName] TEXT NOT NULL,
    [Checksum] TEXT NOT NULL DEFAULT '',
    [Status] TEXT NOT NULL,
    [ElapsedMs] INTEGER NOT NULL DEFAULT 0,
    [Reason] TEXT NULL,
    [Error] TEXT NULL,
    [ExecutedAtUtc] TEXT NOT NULL
);
