-- SSO-32：quant 接入系统展示名按需求改为「Quant Hub」（带空格），与 appsettings 的 Sso:Targets 保持一致。
-- 仅更新已存在的 quant 行；新库由 Clients_seed.sql 直接写入 Quant Hub。
UPDATE [Clients] SET [DisplayName] = N'Quant Hub' WHERE [ClientId] = N'quant' AND [DisplayName] <> N'Quant Hub';
