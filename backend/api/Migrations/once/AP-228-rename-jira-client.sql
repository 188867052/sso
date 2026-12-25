-- AP-228：接入系统标识 jira 改名为 agent-pilot。
-- 新种子可能已先插入 agent-pilot 行：此时清理旧 jira 行；否则原地改名。脚本幂等。
IF EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'jira')
BEGIN
    IF EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = N'agent-pilot')
        DELETE FROM [Clients] WHERE [ClientId] = N'jira';
    ELSE
        UPDATE [Clients] SET [ClientId] = N'agent-pilot', [DisplayName] = N'Agent Pilot' WHERE [ClientId] = N'jira';
END
