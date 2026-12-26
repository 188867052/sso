-- 云地址统一切换为天翼云 IP 117.62.207.234：移除腾讯云 122.51.32.81（含裸 IP）与 agentpilot.ink 域名。
-- 种子脚本对已存在的 ClientId 行不更新，故用本一次性脚本原地改写为与 Seeds/Clients_seed.sql 相同的目标值。
-- 幂等：仅当当前值与目标值不同才写入。
UPDATE [Clients] SET [AllowedRedirectPrefixes] =
    N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://117.62.207.234:8082|http://117.62.207.234'
WHERE [ClientId] = N'jira'
  AND [AllowedRedirectPrefixes] <> N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8082|http://117.62.207.234:8082|http://117.62.207.234';

UPDATE [Clients] SET [AllowedRedirectPrefixes] =
    N'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://117.62.207.234:8080|http://117.62.207.234'
WHERE [ClientId] = N'quant'
  AND [AllowedRedirectPrefixes] <> N'http://localhost:5081|http://localhost:5173|http://127.0.0.1:8080|http://117.62.207.234:8080|http://117.62.207.234';

UPDATE [Clients] SET [AllowedRedirectPrefixes] =
    N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8081|http://117.62.207.234:8081|http://117.62.207.234'
WHERE [ClientId] = N'ledger'
  AND [AllowedRedirectPrefixes] <> N'http://localhost:5082|http://localhost:5174|http://127.0.0.1:8081|http://117.62.207.234:8081|http://117.62.207.234';

UPDATE [Clients] SET [AllowedRedirectPrefixes] =
    N'http://localhost:5174|http://127.0.0.1:8085|http://117.62.207.234:8085|http://117.62.207.234'
WHERE [ClientId] = N'folio'
  AND [AllowedRedirectPrefixes] <> N'http://localhost:5174|http://127.0.0.1:8085|http://117.62.207.234:8085|http://117.62.207.234';

-- workspace：线上历史值为 http://localhost:8000|http://127.0.0.1:8000|http://122.51.32.81:8088，云地址同为天翼云替换。
UPDATE [Clients] SET [AllowedRedirectPrefixes] =
    N'http://localhost:8000|http://127.0.0.1:8000|http://117.62.207.234:8088'
WHERE [ClientId] = N'workspace'
  AND [AllowedRedirectPrefixes] <> N'http://localhost:8000|http://127.0.0.1:8000|http://117.62.207.234:8088';
