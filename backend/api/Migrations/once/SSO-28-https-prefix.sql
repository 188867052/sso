-- SSO-28：为五个接入客户端追加 https 加密入口回跳前缀（nginx 8480/8481/8482/8485/8488）。
-- 幂等：仅当对应 https 前缀尚未存在时追加；与 Seeds/Clients_seed.sql 目标值一致。
UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] + N'|https://117.62.207.234:8482'
WHERE [ClientId] = N'jira' AND [AllowedRedirectPrefixes] NOT LIKE N'%https://117.62.207.234:8482%';

UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] + N'|https://117.62.207.234:8480'
WHERE [ClientId] = N'quant' AND [AllowedRedirectPrefixes] NOT LIKE N'%https://117.62.207.234:8480%';

UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] + N'|https://117.62.207.234:8481'
WHERE [ClientId] = N'ledger' AND [AllowedRedirectPrefixes] NOT LIKE N'%https://117.62.207.234:8481%';

UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] + N'|https://117.62.207.234:8485'
WHERE [ClientId] = N'folio' AND [AllowedRedirectPrefixes] NOT LIKE N'%https://117.62.207.234:8485%';

UPDATE [Clients] SET [AllowedRedirectPrefixes] = [AllowedRedirectPrefixes] + N'|https://117.62.207.234:8488'
WHERE [ClientId] = N'workspace' AND [AllowedRedirectPrefixes] NOT LIKE N'%https://117.62.207.234:8488%';
