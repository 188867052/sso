-- AP-215：入口改用域名 agentpilot.ink，为已存在的 jira / quant 客户端追加域名回跳前缀。
-- 种子脚本用 WHERE NOT EXISTS 不会更新已有行，这里用一次性脚本幂等追加。
UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] || '|http://agentpilot.ink'
WHERE [ClientId] = 'jira' AND [AllowedRedirectPrefixes] NOT LIKE '%agentpilot.ink%';
UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] || '|http://agentpilot.ink'
WHERE [ClientId] = 'quant' AND [AllowedRedirectPrefixes] NOT LIKE '%agentpilot.ink%';
