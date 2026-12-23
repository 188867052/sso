-- 接入 SSO 的两个业务系统。AllowedRedirectPrefixes 用竖线分隔，防止开放重定向。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'jira', 'Agent Pilot', 'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://122.51.32.81:8082|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'jira');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT 'quant', 'QuantFold', 'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://122.51.32.81:8080|http://122.51.32.81', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'quant');
