-- 接入 SSO 的业务系统。AllowedRedirectPrefixes 用竖线分隔，防止开放重定向。
-- 每次启动幂等执行；已存在的 ClientId 由本脚本保持不动（名称以线上为准，见 QUANT/SSO 运维记录）。
-- SSO-24：DisplayName 与回跳白名单逐字段对齐线上 sso.db 的 Clients 表现值（jira=Jira Lite、quant=QuantHub）。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'jira', N'Jira Lite', N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://122.51.32.81:8082|http://122.51.32.81|http://agentpilot.ink', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'jira');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'quant', N'QuantHub', N'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://122.51.32.81:8080|http://122.51.32.81|http://agentpilot.ink', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'quant');

-- SSO-23：以下三个系统线上早已存在，此前只在服务器配置/库里维护、仓库没有登记，补齐使代码与线上一致。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'ledger', N'Ledger 收支账簿', N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8081|http://122.51.32.81:8081|http://122.51.32.81|http://agentpilot.ink', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'ledger');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'folio', N'Folio 文档', N'http://localhost:5174|http://127.0.0.1:8085|http://122.51.32.81:8085|http://122.51.32.81|http://agentpilot.ink', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'folio');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'workspace', N'Workspace', N'http://localhost:8000|http://127.0.0.1:8000', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'workspace');
