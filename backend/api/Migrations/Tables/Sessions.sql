CREATE TABLE IF NOT EXISTS [Sessions] (
    [TokenHash] TEXT NOT NULL CONSTRAINT [PK_SSO_Sessions] PRIMARY KEY,
    [Email] TEXT NOT NULL,
    [CreatedAtUtc] TEXT NOT NULL,
    [ExpiresAtUtc] TEXT NOT NULL,
    [RevokedAtUtc] TEXT NULL
);
CREATE INDEX IF NOT EXISTS [IX_SSO_Sessions_Expires] ON [Sessions] ([ExpiresAtUtc]);
