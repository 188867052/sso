CREATE TABLE IF NOT EXISTS [Clients] (
    [ClientId] TEXT NOT NULL CONSTRAINT [PK_SSO_Clients] PRIMARY KEY,
    [DisplayName] TEXT NOT NULL,
    [AllowedRedirectPrefixes] TEXT NOT NULL,
    [Enabled] INTEGER NOT NULL DEFAULT 1
);
