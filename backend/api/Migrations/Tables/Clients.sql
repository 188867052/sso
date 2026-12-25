IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Clients' AND schema_id = SCHEMA_ID('dbo'))
CREATE TABLE [Clients] (
    [ClientId] NVARCHAR(64) NOT NULL CONSTRAINT [PK_SSO_Clients] PRIMARY KEY,
    [DisplayName] NVARCHAR(120) NOT NULL,
    [AllowedRedirectPrefixes] NVARCHAR(2000) NOT NULL,
    [Enabled] BIT NOT NULL DEFAULT 1
);
