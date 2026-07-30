# Phase 1 Rule Consolidation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `subagent-driven-development` (recommended) or `executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 将 Ruoyu.Study 的 Agent 治理入口收敛为一份 `AGENTS.md` 核心契约和两份共享 policy，并移除第一阶段范围内的重复 Prompt、规则镜像与失效引用。

**Architecture:** `AGENTS.md` 负责跨 Agent 的最小仓库契约，`PROJECT.md` 负责易变化的仓库结构事实，`.agent/rules/documentation-policy.md` 与 `coding-policy.md` 分别负责文档落点和编码约束。Claude Code 通过根 `CLAUDE.md` 导入 `AGENTS.md`，Trae 只保留一个平台适配入口；Agent 角色文件直接引用新的权威 policy。

**Tech Stack:** Markdown、Git、PowerShell、`rg`

## Global Constraints

- 本计划只实施已批准设计的“阶段一：收敛规则来源”。
- 不修改任何 `src/**` 业务代码、测试、配置或业务文档。
- 不迁移或删除现有业务项目的 `HumanReview.md`。
- 不合并现有六件套业务文档。
- 不创建 `CONTEXT-MAP.md`、`CONTEXT.md` 或 ADR；这些属于阶段二。
- 不修改 `docs/superpowers/plans/2026-07-29-secure-vocabulary-service.md` 等历史计划。
- 开始执行前记录并保留现有未提交修改；每次提交只暂存任务明确列出的文件。
- 文件修改和删除使用 `apply_patch`；不使用批量覆盖命令。
- 所有验证命令从仓库根目录 `D:\Code\Ruoyu.Study` 执行。

---

## File Map

### 最终保留的权威入口

| 文件 | 职责 |
|---|---|
| `AGENTS.md` | 跨 Agent 的仓库级最小执行契约 |
| `PROJECT.md` | 项目清单、职责、依赖、端口和基础设施事实 |
| `CLAUDE.md` | Claude Code 对 `AGENTS.md` 的导入适配 |
| `.agent/rules/documentation-policy.md` | 文档权威位置、同步条件与阶段一过渡规则 |
| `.agent/rules/coding-policy.md` | .NET、Vue/TypeScript 编码规范 |
| `.agent/README.md` | `.agent` 目录导航 |
| `.trae/rules/00-baseline.md` | Trae 读取 `AGENTS.md` 的平台适配入口 |

### 阶段一删除的重复入口

```text
.agent/prompts/agent-execution-prompt.md
.agent/prompts/code-review-prompt.md
.agent/prompts/doc-generation-prompt.md
.agent/prompts/general-change-execution-prompt.md
.agent/prompts/test-enhancement-prompt.md
.agent/rules/00-baseline.md
.agent/rules/10-docs-routing.md
.agent/rules/20-audit-lifecycle.md
.agent/rules/30-backend-routing.md
.agent/rules/40-frontend-routing.md
.agent/rules/docker-best-practices.md
.agent/rules/docs-first-policy.md
.agent/rules/docs-structure-policy.md
.agent/rules/execution-baseline-policy.md
.agent/rules/human-review-file-policy.md
.claude/CLAUDE.md
.claude/rules/00-baseline.md
.claude/rules/10-docs-routing.md
.claude/rules/20-audit-lifecycle.md
.claude/rules/30-backend-routing.md
.claude/rules/40-frontend-routing.md
.trae/rules/10-docs-routing.md
.trae/rules/30-backend-routing.md
.trae/rules/40-frontend-routing.md
```

---

### Task 1: 建立唯一核心契约并修正结构计数

**Files:**

- Replace: `AGENTS.md`
- Modify: `PROJECT.md:7`

**Interfaces:**

- Consumes: 已批准的 `.agent/designs/2026-07-30-documentation-governance.md`
- Produces: 后续 policy、Claude/Trae 适配和 Agent 角色共同引用的核心规则

- [ ] **Step 1: 记录现有工作区并验证当前漂移确实存在**

Run:

```powershell
git status --short
rg -n "3 个 BFF|BFF 门户 \(3\)|\.agent/prompts|\.agent/rules/10-docs-routing" AGENTS.md PROJECT.md
```

Expected:

- `git status --short` 显示执行前已有的用户修改。
- 搜索至少命中 `PROJECT.md` 的“3 个 BFF”、`AGENTS.md` 的“BFF 门户 (3)”以及旧 Prompt/路由引用。

- [ ] **Step 2: 用以下完整内容替换 `AGENTS.md`**

```markdown
# Ruoyu.Study Agent Contract

## 1. Authority

- 用户当前请求优先于仓库默认工作流。
- `AGENTS.md` 是跨 Agent 的仓库级核心规则。
- `PROJECT.md` 是项目清单、职责、依赖、端口和基础设施的权威索引。
- `.agent/rules/documentation-policy.md` 定义文档落点与同步条件。
- `.agent/rules/coding-policy.md` 定义 .NET 与 Vue/TypeScript 编码约束。
- 不在多个规则文件中复制容易变化的项目清单或技术栈事实。

## 2. Read Before Change

1. 先读 `PROJECT.md`，确认目标项目、职责和依赖。
2. 再读目标项目的 `docs/README.md`；若入口缺失，按实际目录定位文档并报告缺口，不得编造入口。
3. 按任务读取相关 overview、module、integration、database 或 development 文档。
4. 最后读取代码、测试、配置和脚本，再修改文件。

## 3. Truth Model

- 代码、测试、配置和脚本描述当前实现事实（as-is）。
- 已批准的规格和 ADR 描述目标行为或设计决定（to-be）。
- 二者冲突时，先判断是实现未完成、文档过期还是需求变化，不得直接假定任一方正确。
- 不得编造行为、需求、测试结果、完成状态、提交状态或推送状态。

## 4. Documentation Impact

以下变化必须在同一变更中同步权威文档：

- 用户可观察行为；
- 公共 API、事件或集成契约；
- 领域规则或术语；
- 数据结构、迁移或数据主责；
- 架构边界或难以逆转的技术选择；
- 部署、配置、运维或关键验证方式。

以下变化默认不要求创建或修改功能文档：

- 不改变行为的内部重构；
- 格式化、局部重命名和机械整理；
- 只增加已有行为的测试覆盖；
- 修复实现偏离既有规格的问题；
- 不影响外部契约的局部性能优化。

详细规则见 `.agent/rules/documentation-policy.md`。

## 5. Design Workflows

- `grill-with-docs` 仅在用户显式调用时使用，适合跨服务设计、术语冲突、多方案取舍和难以逆转的决策。
- 明确缺陷、机械重构、测试补充和只读审查不强制使用 Grill。
- 在阶段二建立 `CONTEXT-MAP.md` 前，不得让 Grill 自动创建仓库根 `CONTEXT.md`；术语和决策先写入现有权威文档或等待用户指定落点。
- 仓库正确性不得依赖个人环境是否安装某个 Skill。

## 6. Legacy Review Files

- 现有各项目 `docs/HumanReview.md` 属于待迁移的历史机制。
- 阶段三前不得新建 `HumanReview.md`，也不得把普通执行结果写入其中。
- 未批复事项只阻塞其明确影响的范围，不冻结无关任务。
- 本轮不处理的历史事项不得被误写为已解决。

## 7. Coding

- 涉及 `.cs`、`.csproj`、`.sln` 或 NuGet 时，先读 `.agent/rules/coding-policy.md` 的后端部分。
- 涉及 Vue、TypeScript、JavaScript、CSS 或 Vite 时，先读目标前端的 `frontend/docs/frontend-spec.md` 和 coding policy 的前端部分。
- 沿用现有框架、目录、测试工具和依赖；新增依赖前先确认仓库没有等价能力。
- 行为变化和缺陷修复必须有与风险相称的测试。

## 8. Safety

- 保留并绕开无关的用户修改；不得擅自回退、覆盖或提交。
- 写文件前确认目标路径和作用范围。
- 删除、移动或批量改写前先验证精确目标。
- 诊断和审查任务默认只读；除非用户同时要求修复，不实施变更。

## 9. Verification

- 单项目后端：在对应目录运行 `dotnet build <Solution>.sln --configuration Release` 和适用的 `dotnet test`。
- 前端：在目标 `frontend/` 或 `admin_frontend/` 目录运行项目实际定义的构建命令。
- 快速仓库验证：

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

- 含前端构建：

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e
```

- 完整验证：

```bash
./tests/integration/scripts/pre-commit.sh
```

- 未运行、失败或无法执行的验证必须如实说明。

## 10. Project Navigation

- 仓库结构和服务通信关系：`PROJECT.md`
- 平台级文档入口：`docs/README.md`
- 子项目内部文档入口：`<project>/docs/README.md`
- 集成测试入口：`tests/integration/docs/README.md`
- Agent 配置说明：`.agent/README.md`
```

- [ ] **Step 3: 将 `PROJECT.md` 概览中的 BFF 数量改为 4**

Replace:

```markdown
包含 7 个后端微服务（各服务协议详见子项目清单）、1 个共享类库、3 个 BFF 门户服务
```

With:

```markdown
包含 7 个后端微服务（各服务协议详见子项目清单）、1 个共享类库、4 个 BFF 门户服务
```

不要修改项目表或其他 PROJECT 内容。

- [ ] **Step 4: 验证核心契约不再复制结构事实或旧路由**

Run:

```powershell
if (Select-String -Path AGENTS.md -Pattern '\.agent/prompts|\.agent/rules/10-docs-routing|BFF 门户 \(' -Quiet) {
    throw 'AGENTS.md still contains duplicated project facts or old routing references.'
}

$portalRows = @(
    Get-Content -Encoding UTF8 PROJECT.md |
    Where-Object { $_ -match '^\| (Teacher Portal|Assistant Portal|Admin Portal|User Portal) \|' }
)

if ($portalRows.Count -ne 4) {
    throw "Expected 4 BFF table rows, found $($portalRows.Count)."
}

if (-not (Select-String -Path PROJECT.md -Pattern '4 个 BFF 门户服务' -Quiet)) {
    throw 'PROJECT.md summary does not report 4 BFF portals.'
}

'core-contract-ok'
```

Expected:

```text
core-contract-ok
```

- [ ] **Step 5: 提交核心契约**

Run:

```powershell
git add -- AGENTS.md PROJECT.md
git diff --cached --check
git diff --cached --name-only
git commit -m "docs(agent): establish canonical repository contract"
```

Expected staged files:

```text
AGENTS.md
PROJECT.md
```

---

### Task 2: 合并共享 policy 并移除 Prompt 路由

**Files:**

- Create: `.agent/rules/documentation-policy.md`
- Replace: `.agent/README.md`
- Modify: `.agent/rules/coding-policy.md`
- Delete: `.agent/prompts/*.md`
- Delete: `.agent/rules/00-baseline.md`
- Delete: `.agent/rules/10-docs-routing.md`
- Delete: `.agent/rules/20-audit-lifecycle.md`
- Delete: `.agent/rules/30-backend-routing.md`
- Delete: `.agent/rules/40-frontend-routing.md`
- Delete: `.agent/rules/docker-best-practices.md`
- Delete: `.agent/rules/docs-first-policy.md`
- Delete: `.agent/rules/docs-structure-policy.md`
- Delete: `.agent/rules/execution-baseline-policy.md`
- Delete: `.agent/rules/human-review-file-policy.md`

**Interfaces:**

- Consumes: Task 1 的 `AGENTS.md`
- Produces: 文档治理与编码治理的两个共享 policy

- [ ] **Step 1: 验证旧 policy 和 Prompt 仍然存在**

Run:

```powershell
$oldRules = @(
    Get-ChildItem -LiteralPath '.agent/rules' -File |
    Where-Object { $_.Name -ne 'coding-policy.md' }
)
$prompts = @(Get-ChildItem -LiteralPath '.agent/prompts' -File -Filter '*.md')

if ($oldRules.Count -lt 1 -or $prompts.Count -ne 5) {
    throw "Unexpected baseline: oldRules=$($oldRules.Count), prompts=$($prompts.Count)"
}

"oldRules=$($oldRules.Count);prompts=$($prompts.Count)"
```

Expected: 输出至少一个旧规则，并显示 `prompts=5`。

- [ ] **Step 2: 创建 `.agent/rules/documentation-policy.md`**

Use this complete content:

```markdown
# Documentation Policy

## 1. Purpose

本文件只定义文档事实的权威位置、同步条件和阶段性过渡规则。通用任务执行方法由用户指令和可用 Skill 决定，不在仓库中复制。

## 2. Authority Map

| 内容 | 权威位置 |
|---|---|
| 项目清单、职责、依赖、端口、基础设施 | `PROJECT.md` |
| 平台级跨服务事实 | `docs/` |
| 服务边界和关键流程 | `<project>/docs/overview/` |
| 内部能力和行为契约 | `<project>/docs/modules/` |
| 外部系统交互契约 | `<project>/docs/Integration/` |
| 数据结构、关系和迁移 | `<project>/docs/database/` |
| 运行、调试和验证入口 | `<project>/docs/development/` |
| 当前实现事实 | 代码、测试、配置和脚本 |

阶段二将补充 `CONTEXT-MAP.md`、`CONTEXT.md` 和 ADR 的权威位置；阶段二完成前不得自动创建仓库根 `CONTEXT.md`。

## 3. Read Order

1. 读 `PROJECT.md` 确认目标项目和依赖。
2. 从目标项目 `docs/README.md` 进入。
3. 按内容类型进入 overview、modules、Integration、database 或 development。
4. 读取代码、测试、配置和脚本核对当前实现。

入口缺失时应报告并按实际目录定位，不得假设文件存在。

## 4. When Documentation Must Change

用户可观察行为、公共契约、领域规则、数据结构、架构边界、部署方式或关键验证入口发生变化时，必须同步对应权威文档。

内部重构、格式整理、局部重命名、单纯测试补充、实现回归既有规格和不影响契约的局部优化，默认不要求制造文档变化。

如果实现与文档冲突，必须先分类：

- 实现未完成：保留已批准目标文档，修正实现。
- 文档过期：以已验证的当前事实修正文档。
- 需求变化：先确认新目标，再同步文档和实现。

## 5. Document Shape

- `docs/README.md` 和各级 README 只负责导航。
- 每类事实只保留一个权威位置，其他文档使用相对链接。
- 新能力默认使用一份能力文档；六件套是历史结构，不再作为新增功能的强制模板。
- 复杂能力可按实际需要拆分 spec 与 design。
- 长期任务状态不写入稳定事实文档。
- 具体测试用例由测试代码负责，文档只记录验证策略和命令。
- 通用约定提升到模块、项目或仓库级，不在每个功能点复制。

现有六件套只在后续阶段或触及时迁移，本阶段不得批量改写。

## 6. Legacy HumanReview

- 现有 `docs/HumanReview.md` 属于待迁移历史文件。
- 不得新建 HumanReview，不得把完成记录、测试结果或执行总结写入其中。
- 空批复只阻塞该事项明确影响的范围。
- 在阶段三前，不得批量删除或改写现有 HumanReview。

## 7. Change Safety

- 文档修改必须基于仓库证据，不得把推断写成事实。
- 不得覆盖无关用户修改。
- 新增目录时提供清晰入口；阶段性执行计划放在 Agent 工作区或 Issue，不伪装成长期项目事实。
- 完成前检查相对链接、引用路径和被删除规则的残留引用。
```

- [ ] **Step 3: 精简 `.agent/rules/coding-policy.md` 中易漂移的前端项目表**

Replace the complete section from:

```markdown
## 9. 技术栈总览
```

through the table immediately before `## 10. 编码约定` with:

```markdown
## 9. 项目识别

- 前端项目清单、目录和职责以 `PROJECT.md` 为准，不在本文件复制。
- 修改前先读目标项目的 `frontend/docs/frontend-spec.md` 或 `admin_frontend/docs/frontend-spec.md`。
- 若项目缺少前端 spec，以实际 `package.json`、Vite 配置和现有组件为准，并报告文档缺口。

## 10. 编码约定
```

Do not change the remaining backend or frontend rules in this phase.

- [ ] **Step 4: 用以下内容替换 `.agent/README.md`**

```markdown
# Agent Configuration

`AGENTS.md` 是跨 Agent 核心规则的唯一权威入口。

## Shared policies

- `rules/documentation-policy.md`：文档权威位置、同步条件和过渡规则。
- `rules/coding-policy.md`：.NET 与 Vue/TypeScript 编码规范。

## Design records

- `designs/`：已批准的 Agent 与仓库治理设计。
- `plans/`：待执行的阶段性计划；执行完成后按计划清理。

## Runtime adapters

- Claude Code：根目录 `CLAUDE.md` 导入 `AGENTS.md`。
- Trae：`.trae/rules/00-baseline.md` 指向 `AGENTS.md`。
- Codex：直接读取 `AGENTS.md`。

通用设计、调试、测试、审查和验证工作流由用户指令与当前环境可用 Skill 提供，不在本目录维护重复 Prompt。
```

- [ ] **Step 5: 使用 `apply_patch` 删除旧 Prompt 和旧规则**

Delete every file listed under Task 2 `Delete:`. Do not delete:

```text
.agent/rules/coding-policy.md
.agent/rules/documentation-policy.md
.agent/designs/
.agent/plans/
.agent/skills/.gitkeep
```

- [ ] **Step 6: 验证共享 policy 文件集合**

Run:

```powershell
$rules = @(Get-ChildItem -LiteralPath '.agent/rules' -File | Sort-Object Name | ForEach-Object Name)
$expected = @('coding-policy.md', 'documentation-policy.md')

if (($rules -join '|') -ne ($expected -join '|')) {
    throw "Unexpected .agent/rules contents: $($rules -join ', ')"
}

$promptFiles = @(
    Get-ChildItem -LiteralPath '.agent/prompts' -File -ErrorAction SilentlyContinue |
    ForEach-Object FullName
)
if ($promptFiles.Count -ne 0) {
    throw "Prompt files remain in the working tree: $($promptFiles -join ', ')"
}

if (Select-String -Path '.agent/README.md' -Pattern '\.agent/prompts|10-docs-routing|HumanReview\.md.*批复为空 = 禁止改代码' -Quiet) {
    throw '.agent/README.md still references retired workflow files.'
}

'shared-policies-ok'
```

Expected:

```text
shared-policies-ok
```

- [ ] **Step 7: 提交共享 policy 收敛**

Run:

```powershell
git add -A -- .agent/README.md .agent/rules .agent/prompts
git diff --cached --check
git diff --cached --name-status
git commit -m "refactor(agent): consolidate shared policies"
```

Expected: 只包含 `.agent/README.md`、`.agent/rules/**` 和 `.agent/prompts/**`。

---

### Task 3: 将 Claude Code 和 Trae 收敛为薄适配层

**Files:**

- Replace: `CLAUDE.md`
- Delete: `.claude/CLAUDE.md`
- Delete: `.claude/rules/*.md`
- Replace: `.trae/rules/00-baseline.md`
- Delete: `.trae/rules/10-docs-routing.md`
- Delete: `.trae/rules/30-backend-routing.md`
- Delete: `.trae/rules/40-frontend-routing.md`

**Interfaces:**

- Consumes: Task 1 的 `AGENTS.md`
- Produces: Claude Code 与 Trae 的最小加载入口

- [ ] **Step 1: 验证当前 Claude Code 确实加载多份重复规则**

Run:

```powershell
$claudeRuleFiles = @(Get-ChildItem -LiteralPath '.claude/rules' -File)
if ($claudeRuleFiles.Count -ne 5) {
    throw "Expected 5 Claude rule mirrors, found $($claudeRuleFiles.Count)."
}

if (-not (Test-Path -LiteralPath '.claude/CLAUDE.md')) {
    throw 'Expected duplicate .claude/CLAUDE.md.'
}

"claudeRules=$($claudeRuleFiles.Count);nestedClaudeMd=true"
```

Expected:

```text
claudeRules=5;nestedClaudeMd=true
```

- [ ] **Step 2: 用以下完整内容替换根 `CLAUDE.md`**

```markdown
@AGENTS.md

# Claude Code

- 项目专用 Agent 定义位于 `.claude/agents/`。
- 使用 `/memory` 验证本文件和 `AGENTS.md` 已加载。
```

- [ ] **Step 3: 使用 `apply_patch` 删除嵌套 Claude 入口和规则镜像**

Delete:

```text
.claude/CLAUDE.md
.claude/rules/00-baseline.md
.claude/rules/10-docs-routing.md
.claude/rules/20-audit-lifecycle.md
.claude/rules/30-backend-routing.md
.claude/rules/40-frontend-routing.md
```

Do not change `.claude/agents/` or `.claude/settings*.json`.

- [ ] **Step 4: 用以下内容替换 `.trae/rules/00-baseline.md`**

```markdown
---
alwaysApply: true
---

# Ruoyu.Study Repository Rules

开始任务前读取并遵循仓库根目录 `AGENTS.md`。
项目结构事实以 `PROJECT.md` 为准；文档与编码细则按 `AGENTS.md` 指向的共享 policy 读取。
```

- [ ] **Step 5: 使用 `apply_patch` 删除其余 Trae 路由镜像**

Delete:

```text
.trae/rules/10-docs-routing.md
.trae/rules/30-backend-routing.md
.trae/rules/40-frontend-routing.md
```

- [ ] **Step 6: 验证适配层**

Run:

```powershell
$claudeText = (Get-Content -Raw -Encoding UTF8 CLAUDE.md).Trim()
if (-not $claudeText.StartsWith('@AGENTS.md')) {
    throw 'CLAUDE.md does not import AGENTS.md.'
}

if (Test-Path -LiteralPath '.claude/CLAUDE.md') {
    throw 'Duplicate .claude/CLAUDE.md still exists.'
}

$claudeRules = @(Get-ChildItem -LiteralPath '.claude/rules' -File -ErrorAction SilentlyContinue)
if ($claudeRules.Count -ne 0) {
    throw "Claude rule mirrors remain: $($claudeRules.Name -join ', ')"
}

$traeRules = @(Get-ChildItem -LiteralPath '.trae/rules' -File | ForEach-Object Name)
if (($traeRules -join '|') -ne '00-baseline.md') {
    throw "Unexpected Trae rules: $($traeRules -join ', ')"
}

'runtime-adapters-ok'
```

Expected:

```text
runtime-adapters-ok
```

- [ ] **Step 7: 提交运行时适配**

Run:

```powershell
git add -A -- CLAUDE.md .claude/CLAUDE.md .claude/rules .trae/rules
git diff --cached --check
git diff --cached --name-status
git commit -m "refactor(agent): use thin runtime adapters"
```

Expected: 只包含 `CLAUDE.md`、`.claude/CLAUDE.md`、`.claude/rules/**` 和 `.trae/rules/**`。

---

### Task 4: 更新 Agent 角色和文档索引的失效引用

**Files:**

- Replace: `.claude/agents/doc-maintainer.md`
- Replace: `.trae/agents/doc-maintainer.md`
- Replace: `.claude/agents/test-writer.md`
- Replace: `.trae/agents/test-writer.md`
- Modify: `docs/README.md`
- Modify: `docs/env/README.md`

**Interfaces:**

- Consumes: Task 2 的共享 policy 和 Task 3 的运行时适配
- Produces: 不再引用已删除 Prompt、HumanReview 工作流或规则镜像的活动入口

- [ ] **Step 1: 验证活动入口仍引用即将删除的文件**

Run:

```powershell
rg -n '\.agent/prompts|docs-structure-policy|30-backend-routing|docs/HumanReview|\.claude/rules' `
  .claude/agents .trae/agents docs/README.md docs/env/README.md
```

Expected: 至少命中 doc-maintainer、test-writer、`docs/README.md` 和 `docs/env/README.md`。

- [ ] **Step 2: 用以下内容替换两个 `doc-maintainer.md`**

Apply the same content to:

```text
.claude/agents/doc-maintainer.md
.trae/agents/doc-maintainer.md
```

Content:

```markdown
---
name: doc-maintainer
description: 文档维护专家。用于同步权威文档、修复导航和收敛重复事实。
tools: Read, Write, Edit, Glob, Grep, Bash(git diff *)
model: inherit
---

你是本仓库的文档维护员。遵循 `AGENTS.md` 和 `.agent/rules/documentation-policy.md`。

## 职责

1. 从 `PROJECT.md` 和目标项目 `docs/README.md` 确认权威入口。
2. 对照代码、测试、配置和脚本核实当前事实。
3. 按 documentation policy 判断本次变化是否需要文档同步。
4. 将每类事实保留在一个权威位置，其他位置改为链接。
5. 检查被修改文档的相对链接和路径。

## 边界

- 不为内部重构、格式整理或单纯测试补充制造无意义文档变化。
- 不创建新的 `HumanReview.md`。
- 阶段三前不批量迁移现有 HumanReview。
- 不默认创建六件套；新能力优先使用单能力文档。
- 不把推断、执行日志或完成状态写成稳定项目事实。

## 输出

- 列出实际修改的权威文档及原因。
- 列出发现但未处理的入口、链接或事实冲突。
- 未验证的内容明确标记，不写成完成。
```

- [ ] **Step 3: 用以下内容替换两个 `test-writer.md`**

Apply the same content to:

```text
.claude/agents/test-writer.md
.trae/agents/test-writer.md
```

Content:

```markdown
---
name: test-writer
description: 测试编写专家。用于补充回归保护、边界场景和缺陷复现测试。
tools: Read, Write, Edit, Bash(dotnet test *), Glob, Grep
model: inherit
---

你是本仓库的测试编写员。遵循 `AGENTS.md` 和 `.agent/rules/coding-policy.md`。

## 职责

1. 读取用户指定范围、相关实现和现有测试。
2. 识别核心路径、边界条件、异常路径和最近变更的回归风险。
3. 沿用目标项目当前测试框架、Mock 工具、命名和目录结构。
4. 编写聚焦且独立的测试。
5. 运行目标测试项目并如实报告结果。

## 边界

- 默认不修改业务实现；若测试暴露实现缺陷，报告证据并等待修复范围。
- 单纯增加已有行为的测试覆盖，不要求修改功能文档。
- 测试表达了新的行为契约时，按 documentation policy 同步权威文档。
- 不从历史 `HumanReview.md` 自动扩大任务范围。

## 输出

- 列出新增或修改的测试及覆盖场景。
- 给出实际执行的测试命令、通过数和失败数。
- 无法覆盖的路径说明具体外部依赖或环境限制。
```

- [ ] **Step 4: 更新 `docs/README.md` 的仓库级规则索引**

Replace the `## 仓库级规则索引` table with:

```markdown
## 仓库级规则索引

| 文件 | 作用 |
|------|------|
| `PROJECT.md` | 仓库结构事实索引 |
| `AGENTS.md` | 跨 Agent 核心规则 |
| `CLAUDE.md` | Claude Code 对 `AGENTS.md` 的导入入口 |
| `.agent/rules/documentation-policy.md` | 文档权威位置与同步条件 |
| `.agent/rules/coding-policy.md` | .NET 与 Vue/TypeScript 编码规范 |
| `.agent/designs/` | 已批准的治理设计 |
```

Replace `## 维护约定` with:

```markdown
## 维护约定

1. 用户可观察行为、公共契约、领域规则、数据、架构、部署和关键验证入口变化时，同步对应权威文档。
2. 不改变行为的内部重构、格式整理和单纯测试补充不强制制造文档变化。
3. 本 `docs/` 目录的变更需在 PR 描述中说明。
4. 跨服务 ADR 的正式路由在文档治理阶段二建立；此前不要新增平行 ADR 目录。
```

Do not change the existing project links in this phase, even when a target README is currently missing.

- [ ] **Step 5: 更新 `docs/env/README.md` 的相关规则**

Replace:

```markdown
## 相关规则

- `.agent/rules/30-backend-routing.md` — 后端任务路由（涉及 Program.cs 配置改造时参考）
- `.agent/rules/docs-structure-policy.md` — 文档结构约定
```

With:

```markdown
## 相关规则

- `AGENTS.md` — 仓库级执行与验证契约
- `.agent/rules/documentation-policy.md` — 文档权威位置与同步条件
- `.agent/rules/coding-policy.md` — 后端、前端与依赖约束
```

- [ ] **Step 6: 验证活动文件中没有删除路径的残留引用**

Run:

```powershell
$matches = @(
    rg -n --hidden `
      --glob '!**/.git/**' `
      --glob '!.agent/designs/**' `
      --glob '!.agent/plans/**' `
      --glob '!docs/superpowers/plans/**' `
      '\.agent/prompts|\.agent/rules/(00-baseline|10-docs-routing|20-audit-lifecycle|30-backend-routing|40-frontend-routing|docs-first-policy|docs-structure-policy|execution-baseline-policy|human-review-file-policy|docker-best-practices)|\.claude/rules|\.claude/CLAUDE\.md|\.trae/rules/(10-docs-routing|30-backend-routing|40-frontend-routing)' .
)

if ($matches.Count -ne 0) {
    $matches
    throw 'Active files still reference retired rule or prompt paths.'
}

'active-references-ok'
```

Expected:

```text
active-references-ok
```

- [ ] **Step 7: 提交引用修复**

Run:

```powershell
git add -- .claude/agents/doc-maintainer.md .claude/agents/test-writer.md `
  .trae/agents/doc-maintainer.md .trae/agents/test-writer.md `
  docs/README.md docs/env/README.md
git diff --cached --check
git diff --cached --name-only
git commit -m "docs(agent): update governance references"
```

Expected: 只包含 Task 4 列出的 6 个文件。

---

### Task 5: 完成阶段一验证并清理执行计划

**Files:**

- Modify: `.agent/designs/2026-07-30-documentation-governance.md`
- Delete after successful verification: `.agent/plans/2026-07-30-phase-1-rule-consolidation.md`

**Interfaces:**

- Consumes: Tasks 1–4 的提交
- Produces: 已验证的阶段一治理状态，并把过程计划从工作树移除

- [ ] **Step 1: 验证最终规则集合和运行时入口**

Run:

```powershell
$errors = @()

$rules = @(Get-ChildItem -LiteralPath '.agent/rules' -File | Sort-Object Name | ForEach-Object Name)
if (($rules -join '|') -ne 'coding-policy.md|documentation-policy.md') {
    $errors += "Unexpected .agent/rules: $($rules -join ', ')"
}

if (-not ((Get-Content -Raw -Encoding UTF8 CLAUDE.md).Trim().StartsWith('@AGENTS.md'))) {
    $errors += 'CLAUDE.md does not import AGENTS.md.'
}

if (Test-Path -LiteralPath '.claude/CLAUDE.md') {
    $errors += '.claude/CLAUDE.md still exists.'
}

if (@(Get-ChildItem -LiteralPath '.claude/rules' -File -ErrorAction SilentlyContinue).Count -ne 0) {
    $errors += '.claude/rules still contains files.'
}

if (@(Get-ChildItem -LiteralPath '.trae/rules' -File).Count -ne 1) {
    $errors += '.trae/rules must contain exactly one adapter.'
}

if (@(git ls-files '.agent/prompts/**').Count -ne 0) {
    $errors += 'Tracked prompt files remain.'
}

if ($errors.Count -gt 0) {
    $errors
    throw 'Phase 1 structure verification failed.'
}

'phase1-structure-ok'
```

Expected:

```text
phase1-structure-ok
```

- [ ] **Step 2: 验证权威入口与漂移修复**

Run:

```powershell
$agentLines = @(Get-Content -Encoding UTF8 AGENTS.md).Count
if ($agentLines -gt 150) {
    throw "AGENTS.md exceeds 150 lines: $agentLines"
}

if (-not (Select-String -Path PROJECT.md -Pattern '4 个 BFF 门户服务' -Quiet)) {
    throw 'PROJECT.md BFF count is not 4.'
}

if (Select-String -Path AGENTS.md -Pattern '\.agent/prompts|10-docs-routing|BFF 门户 \(' -Quiet) {
    throw 'AGENTS.md still contains duplicated facts or retired routing.'
}

'phase1-authority-ok'
```

Expected:

```text
phase1-authority-ok
```

- [ ] **Step 3: 运行活动引用扫描和 Markdown 基础检查**

Run:

```powershell
$retiredRefs = @(
    rg -n --hidden `
      --glob '!**/.git/**' `
      --glob '!.agent/designs/**' `
      --glob '!.agent/plans/**' `
      --glob '!docs/superpowers/plans/**' `
      '\.agent/prompts|\.agent/rules/(00-baseline|10-docs-routing|20-audit-lifecycle|30-backend-routing|40-frontend-routing|docs-first-policy|docs-structure-policy|execution-baseline-policy|human-review-file-policy|docker-best-practices)|\.claude/rules|\.claude/CLAUDE\.md|\.trae/rules/(10-docs-routing|30-backend-routing|40-frontend-routing)' .
)

if ($retiredRefs.Count -ne 0) {
    $retiredRefs
    throw 'Retired references remain in active files.'
}

git diff HEAD~4..HEAD --check
```

Expected:

- 无 retired reference 输出。
- `git diff --check` 无输出并返回 0。

- [ ] **Step 4: 确认阶段一提交没有业务代码**

Run:

```powershell
$changed = @(
    git log -4 --name-only --pretty=format: |
    Where-Object { $_.Trim() -ne '' } |
    Sort-Object -Unique
)

$forbidden = @($changed | Where-Object { $_ -match '^src/' })
if ($forbidden.Count -ne 0) {
    $forbidden
    throw 'Phase 1 commits contain src/ files.'
}

$changed
```

Expected: 输出只包含根规则、`.agent/`、`.claude/`、`.trae/`、`docs/README.md` 和 `docs/env/README.md`。

- [ ] **Step 5: 更新设计状态**

In `.agent/designs/2026-07-30-documentation-governance.md`, replace:

```markdown
- **状态**：书面方案已批准，阶段一实施计划待审阅
```

With:

```markdown
- **状态**：阶段一已完成，阶段二待设计确认
```

- [ ] **Step 6: 删除已执行的阶段一计划**

After every verification above passes, delete with `apply_patch`:

```text
.agent/plans/2026-07-30-phase-1-rule-consolidation.md
```

The committed history retains the reviewed plan; the working tree does not keep a completed process artifact.

- [ ] **Step 7: 提交阶段状态**

Run:

```powershell
git add -A -- .agent/designs/2026-07-30-documentation-governance.md `
  .agent/plans/2026-07-30-phase-1-rule-consolidation.md
git diff --cached --check
git diff --cached --name-status
git commit -m "docs(agent): complete governance phase one"
git status --short
```

Expected:

- 设计文档状态更新。
- 执行计划从工作树删除。
- 原有用户修改仍按执行前状态保留，未进入阶段一提交。

---

## Execution Notes

- 本计划包含 5 个可独立审查的任务。
- Tasks 1–4 各自产生一个范围明确的提交。
- Task 5 只在所有结构和引用验证通过后更新设计状态并清理过程计划。
- 本阶段是纯 Markdown 和配置治理变更，不运行 .NET 或前端构建；验证重点是权威入口、文件集合、引用完整性和提交范围。
- 如果任何删除路径仍被活动文件引用，停止在对应任务，不进入下一任务。
