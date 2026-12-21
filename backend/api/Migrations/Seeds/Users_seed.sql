-- SSO 中央账号：默认管理员与演示用户，口令均为 123（PBKDF2 v1，310000 次迭代）。
-- 每次启动执行，按邮箱幂等；已有账户不覆盖运行时修改过的密码。
INSERT INTO [Users] ([Email], [DisplayName], [PasswordHash], [IsAdmin], [CreatedAtUtc])
SELECT '542153354@qq.com', '系统管理员', 'v1.mj8cflstgEbxqcPntdIIFA==.IRL8kACDcdFn3CS5hBgrqYwoZejvyJ9TRFbflIFfcWY=', 1, datetime('now')
WHERE NOT EXISTS (SELECT 1 FROM [Users] WHERE [Email] = '542153354@qq.com');

INSERT INTO [Users] ([Email], [DisplayName], [PasswordHash], [IsAdmin], [CreatedAtUtc])
SELECT 'demo@sso.com', '演示用户', 'v1.xOkbei+NBjUefJpLPWCC9Q==.dvGu9p1Wz6sa6q3ICDDgZjEWsMngKtvX26FcX0XK4E0=', 0, datetime('now')
WHERE NOT EXISTS (SELECT 1 FROM [Users] WHERE [Email] = 'demo@sso.com');
