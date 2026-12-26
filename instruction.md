# SSO 项目指令

> **AI 助手必读**：修改仓库前先阅读本文。主流 AI 编码工具（Cursor / Claude Code / Codex / GitHub Copilot 等）会自动发现并加载仓库根目录指令文件。

## 0. 最高优先级规则：每次改动必须同步到 Jira（Track）

**顺序铁律（适用于所有项目：JIRA / QUANT / SSO / WORKSPACE 等）：先提交代码 → 建 PR 并 merge → 部署成功 → `/api/health` 返回 ok → 线上校验通过，最后才更新 Jira（补 comment + 置 `Done`）。绝不允许先更新 Jira 再部署/改代码，否则 Jira 记录与线上真实状态不符会被打回；若部署/校验尚未完成，宁可先不动 Jira。**

**每次有新的改动（代码、配置、部署、文档、界面等任何变更），都必须在 Jira 项目 `SSO` 的看板中创建一条 issue 记录，便于 track。**

- 看板地址：<http://122.51.32.81:8082/p/SSO/board>
- 项目 Key：`SSO`（列：To Do / In Progress / Done）
- 记录内容至少包含：变更时间、影响范围（文件/目录）、具体改动、验证结果、线上地址（如已部署）。
- **description 只在创建时写一次**：作为本次变更的原始快照。创建后新增的验证结果、PR 链接、merge commit、部署结果、后续决策等，**必须追加 comment**，禁止反复覆盖 description。
- **最高优先级：禁止改动用户已在 Jira 添加的描述（description）**：无论用户填写的是纯文本、HTML、含附件引用的内容，任何 agent、脚本、seed 或批量数据修复都**不得覆盖、精简、清空或改写**已有 issue 的 description；「先备份到 comment 再精简」同样禁止。发现被误改时须立即从 comment 备份或历史记录恢复原描述，并停用导致覆盖的自动脚本/seed。所有补充一律以 comment 追加。
- 追加 comment（`IssueId` 用详情页 URL `/p/SSO/issues/{id}` 里的数字）：

```bash
curl -X POST -H "Content-Type: application/json" -H "Authorization: Bearer <token>" \
  -d '{"body":"<p><strong>需求</strong>：...</p><p><strong>改动</strong>：...</p><p><strong>验证</strong>：...</p><p><strong>关联</strong>：<a href=\"https://github.com/188867052/sso/pull/N\">PR #N</a>（Merged）</p>"}' \
  http://122.51.32.81:8082/api/issues/<IssueId>/comments
```

**comment 格式规范**：使用 HTML 富文本分段并加粗类目（**需求** → **改动** → **验证** → **关联**，可选 **附注**），禁止一整段无换行纯文本；以需求为主、着重讲改了什么与用户可见效果，根因/过程精简。裸 URL 后留空格换行或用 `<a href="...">`。

**状态流转（参考 `jira/instruction.md` 0.1 / 0.2，硬性要求）**：开工即置 `In Progress`；部署成功、`/api/health` ok 且线上校验通过后置 `Done` 并追加收尾 comment；**Agent 不得自置 `Close`（仅人工验收后关闭）**；每次变更状态都必须同时追加 comment 说明原因与当前策略，作者为 Agent。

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

### 0.1 代码提交必须走 Pull Request（提交代码 → 建 PR → merge，禁止直接 push 到 main）

**任何代码改动都不能直接提交到 `main`。必须走完整 PR 流程：建分支 → 提交 → push 分支 → 创建 PR → merge 到 main。**

- **commit title 必须带 Jira 编号**，统一格式：`<type>: SSO-<编号> <简短描述>`（例如 `fix: SSO-21 收尾 comment 作者改回 Agent + 幂等 seed`）。`<type>` 取 `feat` / `fix` / `chore` / `docs` / `refactor` 等;编号必须来自本仓库 issue 所对应的 `SSO` 看板 issue；描述跟在编号后、简明扼要。没有对应 issue 的改动先在 `SSO` 看板建 issue 再提交。squash merge 的 `commit_title` 同样遵守此格式。

- 本仓库当前为本地仓库（未配置 GitHub remote）。若已添加 remote（如 `https://github.com/188867052/sso.git`），按下列 GitHub PR 流程；未配置 remote 时用等价的本地分支 merge 流程（见后）。
- 认证：本机 git credential manager 已配置；调 GitHub API 取 token：

```bash
TOKEN=$(printf "protocol=https\nhost=github.com\n\n" | git credential fill | grep '^password=' | cut -d= -f2-)
```

- GitHub PR 流程（有 remote 时）：

```bash
# 1) 同步 main
git checkout main && git pull origin main

# 2) 建分支并提交
git checkout -b feature/<简短描述>
git add -A && git commit -m "feat: SSO-<编号> 改动说明"

# 3) push 分支
git push -u origin feature/<简短描述>

# 4) 创建 PR
curl -X POST -H "Authorization: Bearer $TOKEN" -H "Accept: application/vnd.github+json" \
  -H "Content-Type: application/json" \
  -d '{"title":"SSO-<编号> 改动说明","head":"feature/<简短描述>","base":"main","body":"变更内容/验证结果"}' \
  https://api.github.com/repos/188867052/sso/pulls

# 5) squash merge（<PR号> 为上一步返回的 number）
curl -X PUT -H "Authorization: Bearer $TOKEN" -H "Accept: application/vnd.github+json" \
  -H "Content-Type: application/json" \
  -d '{"commit_title":"feat: SSO-<编号> 改动说明 (#<PR号>)","merge_method":"squash"}' \
  https://api.github.com/repos/188867052/sso/pulls/<PR号>/merge

# 6) 本地同步并清理分支
git checkout main && git pull origin main
git branch -d feature/<简短描述> && git push origin --delete feature/<简短描述>
```

- 本地等价流程（无 remote 时，保留 PR 语义：分支 → 提交 → 合并回 main，快进合并）：

```bash
git checkout main && git checkout -b feature/<简短描述>
git add -A && git commit -m "feat: SSO-<编号> 改动说明"
git checkout main && git merge --ff-only feature/<简短描述>
git branch -d feature/<简短描述>
```

- 验证：GitHub PR 页面显示 `Merged`（或本地 merge 成功）；本地 `git log` 能看到 merge commit；工作区干净。
- 配套：merge 后给相关 Jira issue 补 comment，带 PR 链接（如有）与 merge commit 链接。

### 0.2 自动 UI 测试与 Test Evidence（强制）

**适用范围**：任何涉及前端、页面、交互、路由、样式或登录 / SSO 跳转的改动（包括仅改配置但影响界面的情况）。禁止只靠手动点击或肉眼检查代替自动化 UI 测试。

**自动 UI 测试要求**：
- 必须使用浏览器自动化（推荐 Playwright）编写并运行可重复的端到端用例，覆盖本次改动的关键路径与相关回归路径（例如：登录 → 管理台选择系统 → 签票回跳 Agent Pilot / Quant Hub → 全局登出）。
- 必须在**部署后针对线上地址**执行；本地通过不能替代线上复测。若仓库尚无 UI 测试框架，改动时一并补齐（`e2e/` 用例 + `npm run test:e2e` 脚本），不得以此为由跳过。
- 同时运行 `npm run typecheck`、`npm run build` 与 `dotnet build`，把命令与通过结果记入 Jira comment。

**Test Evidence（必须随 Jira comment 提交，至少二选一，推荐两者都给）**：
1. **截图**：自动 UI 测试在关键步骤生成 PNG 截图，保存到 `artifacts/ui-evidence/<ISSUE-KEY>/`（如 `artifacts/ui-evidence/SSO-13/login.png`），在 comment 中写明截图路径或上传附件；必须是本次线上版本的真实渲染结果。截图不提交 git（必要时加入 `.gitignore`），仅本地留存供 Jira 附件使用。
2. **测试流程**：可复现的步骤化记录，至少包含测试地址、测试账号、逐步操作、每步预期与实际结果、执行命令、通过 / 失败结论。

**与顺序铁律的衔接**：自动 UI 测试未通过、或 Jira comment 未附 test evidence 时，**禁止**将 issue 置为 `Done`，也禁止写「线上校验通过」；修复后必须重跑并补充证据。

### 0.3 issue 工作流状态与 agent 职责边界

SSO 看板工作流共 5 列：`Draft`（草稿）→ `To Do`（待办）→ `In Progress`（进行中）→ `Done`（已完成）→ `Close`（关闭）。

**agent 必须按执行进度主动更新 issue 状态**（硬性要求，不要忘记）：

- **一开始处理某个 issue（动手改代码前）就立刻把状态改成 `In Progress`**，不要等全部做完才改；处理前先读取 `autoExecute`（`GET /api/issues/key/<KEY>` 的 `autoExecute` 字段）。
- **提交、部署成功、`/api/health` ok、线上自动 UI 测试通过且 test evidence 已写入 comment 后，才把状态改成 `Done`**（遵守 0 节顺序铁律）。
- **不要自己改成 `Close`**；`Close` 只能由人工验收通过后关闭。
- 更新状态用 `POST /api/issues/<IssueId>/move`，body 为 `{"columnId": <目标列 id>}`；列 id 从 `GET /api/projects/SSO` 的 `columns` 取（SSO 看板：`In Progress`=12，`Done`=125）。
- `autoExecute=false` 只约束「不要自动 merge / 部署」，**不代表可以不更新状态**：开始处理必须置 `In Progress`；若按约定把代码留在分支等待确认，保持 `In Progress` 并在 comment 中说明，待部署校验通过后再置 `Done`。

## 1. 项目概览

自研单点登录服务（票据 + 一次性校验，无第三方认证框架）。ASP.NET Core .NET 10 + SQL Server（MSSQL）+ React/Vite/TypeScript。

- 线上地址：<http://122.51.32.81:8083>（systemd 服务 `sso.service`，端口 8083）
- 本仓库路径：`D:\repos\sso`
- 账号（口令均为 `123`，均为管理员）：`admin@sso.com`（管理员）、`agent@sso.com`（供 Agent 使用）。种子脚本每次启动清理白名单外账号，只保留这两个。

## 2. 架构与流程

| 层 | 技术 |
|---|---|
| 后端 | .NET 10 / ASP.NET Core Web API / EF Core / SQL Server |
| 前端 | React + Vite + TypeScript + 原生 location 路由（无路由框架） |
| 数据库 | SQL Server（MSSQL，库名 `sso`），启动自动幂等迁移（`Migrations/Tables/*.sql` + `Seeds/*.sql`） |
| 部署 | `deploy/deploy.ps1`（PowerShell）/ `deploy/deploy.sh`（Git Bash）via SSH/SCP |

- 登录：`POST /api/auth/login` → HttpOnly 会话 Cookie + 一次性 ticket（120s，绑定 clientId + redirectUri）。
- 换票：业务系统后端 `POST /api/sso/tickets/validate`（clientSecret 校验、票据一次性消费）。
- 授权免密：`GET /api/auth/authorize`（已有 SSO 会话直接签发票据回跳业务系统）。
- 门户模式：直接打开 `/login` 登录后进入管理台 `/`，在管理台选择进入 Agent Pilot / Quant Hub；业务系统发起的 SSO 登录仍回跳对应系统。
- 接入系统：`Clients` 表 + `Sso:Clients` 配置，AllowedRedirectPrefixes 用 `|` 分隔，防开放重定向。

## 3. 前端约定

- 浅色主题：`frontend/src/styles.css` 中 `color-scheme: light`，白底卡片 + 蓝色主色（`#2563eb`）。
- 登录页账号列表可点击自动填充；邮箱/密码初始值留空，不预填。
- 管理台从 `GET /api/sso/config` 读取目标系统清单，不设默认目标。

## 4. 提交前检查清单

- [ ] **已在 Jira `SSO` 看板创建 issue 记录本次改动**；后续补充已追加 comment，未反复改 description（最高优先级）
- [ ] **开始处理时已把 issue 置为 `In Progress`；部署与线上 UI 测试通过后补 comment 并置 `Done`**（见 0.3）
- [ ] **涉及 UI 的改动已执行自动 UI 测试，并在 Jira comment 附 test evidence（截图或测试流程）**（见 0.2）
- [ ] `dotnet build api.csproj` 通过；`npm run build` 通过
- [ ] 迁移脚本已加入对应 `_Order.txt`，已执行的一次性脚本未改动
- [ ] 部署前确认 `NO_PROXY=122.51.32.81`，部署后校验 `/api/health` 与换票链路

## 评论身份标记（AP-131）

- 任何 agent（AI 助手，如 TRAE、Work Buddy、Cursor 等）在 issue 下追加 comment 时，**正文开头必须标注自身身份**，格式为方括号标记，例如 `[TRAE]`、`[Work Buddy]`；可与状态说明写在一起：`[TRAE] 状态：To Do → In Progress…`。
- 同一个 agent 在同一 issue 的后续 comment 保持同一身份标记；人工账号写入的 comment 不需要标记。
- 目的：多个 AI 助手并行处理时，人能一眼看出每条 comment 由谁产出，便于回溯。
