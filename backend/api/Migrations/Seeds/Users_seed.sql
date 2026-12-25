-- SSO 中央账号：只保留 Agent 与管理员两个账户，均为管理员，口令均为 123（PBKDF2 v1，310000 次迭代）。
-- 每次启动执行：先清理白名单外的账号（含其会话与票据），再按邮箱幂等插入，避免旧账号残留。
DELETE FROM [Sessions] WHERE [Email] NOT IN (N'agent@sso.com', N'admin@sso.com');
DELETE FROM [Tickets] WHERE [Email] NOT IN (N'agent@sso.com', N'admin@sso.com');
DELETE FROM [Users] WHERE [Email] NOT IN (N'agent@sso.com', N'admin@sso.com');

INSERT INTO [Users] ([Email], [DisplayName], [PasswordHash], [IsAdmin], [CreatedAtUtc])
SELECT N'admin@sso.com', N'管理员', N'v1.mj8cflstgEbxqcPntdIIFA==.IRL8kACDcdFn3CS5hBgrqYwoZejvyJ9TRFbflIFfcWY=', 1, SYSUTCDATETIME()
WHERE NOT EXISTS (SELECT 1 FROM [Users] WHERE [Email] = N'admin@sso.com');

INSERT INTO [Users] ([Email], [DisplayName], [PasswordHash], [IsAdmin], [CreatedAtUtc])
SELECT N'agent@sso.com', N'Agent', N'v1.xOkbei+NBjUefJpLPWCC9Q==.dvGu9p1Wz6sa6q3ICDDgZjEWsMngKtvX26FcX0XK4E0=', 1, SYSUTCDATETIME()
WHERE NOT EXISTS (SELECT 1 FROM [Users] WHERE [Email] = N'agent@sso.com');
