# SSO 项目指令

> **AI 助手必读**：修改仓库前先阅读本文。主流 AI 编码工具（Cursor / Claude Code / Codex / GitHub Copilot 等）会自动发现并加载仓库根目录指令文件。

## 0. 最高优先级规则：每次改动必须同步到 Jira（Track）

**每次有新的改动（代码、配置、部署、文档、界面等任何变更），都必须在 Jira 项目 `SSO` 的看板中创建一条 issue 记录，便于 track。**

- 看板地址：<http://122.51.32.81:8082/p/SSO/board>
- 项目 Key：`SSO`（列：To Do / In Progress / Done）
- 记录内容至少包含：变更时间、影响范围（文件/目录）、具体改动、验证结果、线上地址（如已部署）。
- 类型建议：新功能 `Story`、界面/配置调整 `Task`、缺陷修复 `Bug`；优先级一般 `Medium`，重要修复 `High`。
- 可通过 Jira API 创建（需 Bearer Token）：

```bash
# 1) 登录取 token（演示管理员）
curl -X POST -H "Content-Type: application/json" \
  -d '{"email":"admin@jira.local","password":"Passw0rd!"}' \
  http://122.51.32.81:8082/api/auth/login

# 2) 创建 issue（列 ID 从 GET /api/projects/SSO 的 columns 获取）
curl -X POST -H "Content-Type: application/json" -H "Authorization: Bearer <token>" \
  -d '{"title":"...","description":"...","type":"Task","priority":"Medium","columnId":11}' \
  http://122.51.32.81:8082/api/projects/SSO/issues
```

> 该规则同样适用于 `D:\repos\jira` 与 `D:\repos\quant` 中与 SSO 相关的改动：一并记录到 `SSO` 看板。

## 1. 项目概览

自研单点登录服务（票据 + 一次性校验，无第三方认证框架）。ASP.NET Core .NET 10 + SQLite + React/Vite/TypeScript。

- 线上地址：<http://122.51.32.81:8083>（systemd 服务 `sso.service`，端口 8083）
- 本仓库路径：`D:\repos\sso`
- 账号（口令均为 `123`）：`542153354@qq.com`（默认管理员）、`demo@sso.com`（演示用户）

## 2. 架构与流程

| 层 | 技术 |
|---|---|
| 后端 | .NET 10 / ASP.NET Core Web API / EF Core / SQLite |
| 前端 | React + Vite + TypeScript + React Router |
| 数据库 | SQLite，线上主库 `/var/lib/sso/sso.db`，启动自动幂等迁移（`Migrations/Tables/*.sql` + `Seeds/*.sql`） |
| 部署 | `deploy/deploy.ps1`（PowerShell）/ `deploy/deploy.sh`（Git Bash）via SSH/SCP |

- 登录：`POST /api/auth/login` → HttpOnly 会话 Cookie + 一次性 ticket（120s，绑定 clientId + redirectUri）。
- 换票：业务系统后端 `POST /api/sso/tickets/validate`（clientSecret 校验、票据一次性消费）。
- 授权免密：`GET /api/auth/authorize`（已有 SSO 会话直接签发票据回跳业务系统）。
- 门户模式：直接打开 `/login` 登录后进入管理台 `/`，在管理台选择进入 Jira Lite / QuantFold；业务系统发起的 SSO 登录仍回跳对应系统。
- 接入系统：`Clients` 表 + `Sso:Clients` 配置，AllowedRedirectPrefixes 用 `|` 分隔，防开放重定向。

## 3. 前端约定

- 浅色主题：`frontend/src/styles.css` 中 `color-scheme: light`，白底卡片 + 蓝色主色（`#2563eb`）。
- 登录页账号列表可点击自动填充；邮箱/密码初始值留空，不预填。
- 管理台从 `GET /api/sso/config` 读取目标系统清单，不设默认目标。

## 4. 提交前检查清单

- [ ] **已在 Jira `SSO` 看板创建 issue 记录本次改动**（最高优先级）
- [ ] `dotnet build api.csproj` 通过；`npm run build` 通过
- [ ] 迁移脚本已加入对应 `_Order.txt`，已执行的一次性脚本未改动
- [ ] 部署前确认 `NO_PROXY=122.51.32.81`，部署后校验 `/api/health` 与换票链路
