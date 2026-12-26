-- AP-228：接入系统标识 jira 改名为 agentpilot。
-- 注意：SSO MigrationRunner 按分号拆分语句，这里只保留两条独立语句，不写 BEGIN/END 块。
DELETE FROM [Clients] WHERE [ClientId] = N'jira' AND EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'agentpilot');
UPDATE [Clients] SET [ClientId] = N'agentpilot', [DisplayName] = N'Agent Pilot' WHERE [ClientId] = N'jira';
