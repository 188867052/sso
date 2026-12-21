CREATE TABLE IF NOT EXISTS [Tickets] (
    [Ticket] TEXT NOT NULL CONSTRAINT [PK_SSO_Tickets] PRIMARY KEY,
    [ClientId] TEXT NOT NULL,
    [Email] TEXT NOT NULL,
    [DisplayName] TEXT NOT NULL,
    [RedirectUri] TEXT NOT NULL,
    [CreatedAtUtc] TEXT NOT NULL,
    [ExpiresAtUtc] TEXT NOT NULL,
    [ConsumedAtUtc] TEXT NULL
);
CREATE INDEX IF NOT EXISTS [IX_SSO_Tickets_Expires] ON [Tickets] ([ExpiresAtUtc]);
