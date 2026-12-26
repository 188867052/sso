-- 接入 SSO 的业务系统。AllowedRedirectPrefixes 用竖线分隔，防止开放重定向。
-- 每次启动幂等执行；已存在的 ClientId 由本脚本保持不动（名称以线上为准，见 QUANT/SSO 运维记录）。
-- SSO-24：DisplayName 与回跳白名单逐字段对齐线上 SQL Server 库 Clients 表现值（jira=Jira Lite、quant=Quant Hub）。
-- 云地址统一为天翼云 IP 117.62.207.234（原腾讯云 122.51.32.81 与 agentpilot.ink 域名已移除，见 once 迁移脚本）。
-- SSO-28：追加 https 加密入口前缀（nginx 8480/8481/8482/8485/8488 → 对应 http 端口）。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'agentpilot', N'Agent Pilot', N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://117.62.207.234:8082|http://117.62.207.234|https://117.62.207.234:8482', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'agentpilot');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'quant', N'Quant Hub', N'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://117.62.207.234:8080|http://117.62.207.234|https://117.62.207.234:8480', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'quant');

-- SSO-23：以下三个系统线上早已存在，此前只在服务器配置/库里维护、仓库没有登记，补齐使代码与线上一致。
INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'ledger', N'Ledger 收支账簿', N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8081|http://117.62.207.234:8081|http://117.62.207.234|https://117.62.207.234:8481', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'ledger');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'folio', N'Folio 文档', N'http://localhost:5174|http://127.0.0.1:8085|http://117.62.207.234:8085|http://117.62.207.234|https://117.62.207.234:8485', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'folio');

INSERT INTO [Clients] ([ClientId], [DisplayName], [AllowedRedirectPrefixes], [Enabled])
SELECT N'workspace', N'Workspace', N'http://localhost:8000|http://127.0.0.1:8000|http://117.62.207.234:8088|https://117.62.207.234:8488', 1
WHERE NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'workspace');
