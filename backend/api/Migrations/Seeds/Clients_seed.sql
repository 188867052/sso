-- 接入 SSO 的业务系统（与线上 sso.db 的 Clients 表保持一致，QH/SSO-24 对齐）。
-- AllowedRedirectPrefixes 用竖线分隔，防止开放重定向。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'folio', 'Folio 文档', 'http://localhost:5174|http://127.0.0.1:8085|http://122.51.32.81:8085|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'folio');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'jira', 'Jira Lite', 'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://122.51.32.81:8082|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'jira');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'ledger', 'Ledger 收支账簿', 'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8081|http://122.51.32.81:8081|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'ledger');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'quant', 'QuantHub', 'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://122.51.32.81:8080|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'quant');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'workspace', 'Workspace', 'http://localhost:8000|http://127.0.0.1:8000', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'workspace');
