---
alwaysApply: true
---
# 仓库常驻规则（alwaysApply）

本文件合并了所有必须始终加载的规则，确保 Trae 每次会话都能完整获取。

---

## 一、仓库基线

- 先遵循 `AGENTS.md` 中的仓库级规则。
- 首次进入仓库时，先读 `PROJECT.md` 了解项目结构与子项目关系，再按任务进入对应子项目。
- 先读 docs，再读代码，再修改文件。
- **行为变化必须先改正式文档，再改代码。文档未更新前，禁止直接修改实现代码。**
- 代码是最终事实源，文档必须同步更新。
- 不得编造成果、验证结果或推送结果。
- 不得回退无关的用户改动。
- **目录结构事实**：以 `PROJECT.md` 记录为准。写文件前必须先确认目标路径实际存在。

### PROJECT.md 维护规则

`PROJECT.md` 是仓库级项目事实索引，记录子项目清单、职责、技术栈、依赖关系和基础设施。

当发生以下变更时，必须同步更新 `PROJECT.md`：
- 新增、删除、重命名子项目
- 子项目职责边界发生变化
- 子项目间依赖关系发生变化
- 新增、删除顶层目录结构
- 基础设施组件或端口发生变化

`PROJECT.md` 只记录结构事实，不记录过程性信息。

读取 `PROJECT.md` 后，快速比对"辅助目录"表中列出的目录与仓库根目录下的实际目录。若发现不一致，自动更新使其与事实一致。

---

## 二、文档先行强制规则

**改代码之前，必须先改文档。文档未更新前，禁止直接修改实现代码。**

### 执行顺序（必须严格按此）

1. **读文档** → 理解当前状态和需求
2. **更新正式文档** → 在改代码前，先更新 docs 中受影响的正式文档（02-SPEC、03-DESIGN、05-TESTS 等）
3. **改代码** → 文档已更新后，才能修改代码
4. **回写文档** → 代码变更后，确认文档与代码一致

### 什么算"正式文档"

- `docs/modules/` 和 `docs/Integration/` 下的 01-06 六件套
- `docs/overview/` 下的总览文档
- `docs/database/` 下的数据库事实
- `docs/development/` 下的开发验证文档

### 什么不算"正式文档"（不替代正式文档更新）

- `docs/HumanReview.md` — 仅记录需人工介入的事项
- `docs/AgentExecutionAudit.md` — 过程产物，需收敛到 HumanReview.md
- 任何审计/审阅类过程文件

### 常见违反场景（禁止）

| 场景 | 正确做法 |
|------|---------|
| 发现 bug 直接改代码 | 先在 02-SPEC 或 05-TESTS 中记录问题和预期行为，再改代码 |
| 补 UT 直接写测试文件 | 先更新 05-TESTS.md 记录新增测试场景，再写测试代码 |
| 修复参数校验直接改 controller | 先更新 02-SPEC/03-DESIGN 记录校验规则，再改代码 |
| 重构代码直接改 | 先更新 03-DESIGN 记录新设计，再改代码 |

---

## 三、审计文档生命周期

- 统一遵循 `.agent/rules/human-review-file-policy.md`。
- 各项目 `docs/` 下最终只保留一个人工审核文件：`docs/HumanReview.md`。
- 已解决项必须在本轮内移除；若无遗留问题，直接删除 `docs/HumanReview.md`。
- 不在最终人工审核文件中保留已完成记录、已通过检查、历史已解决问题或过程性结果。
- 旧的 `AgentExecutionAudit.md`、`AgentReviewNotes.md` 等过程文件，触及时收敛到 `docs/HumanReview.md`，收敛后删除旧文件。
- `HumanReview.md` 只保留仍需人工介入的事项，**批复为空 = 禁止改代码**。

---

## 条件加载规则索引

以下规则按条件加载，不在此文件中重复：
- `.agent/rules/10-docs-routing.md` — 文档与模板路由（涉及文档/功能落地/bug修复时加载）
- `.agent/rules/30-backend-routing.md` — 后端 (.NET) 任务路由（涉及 *.cs/*.csproj 时加载）
- `.agent/rules/40-frontend-routing.md` — 前端任务路由（涉及 *.vue/*.ts 时加载）
- `.agent/rules/human-review-file-policy.md` — 人工审核文件详细规则
- `.agent/rules/docs-structure-policy.md` — docs 结构规则
- `.agent/rules/coding-policy.md` — 编码共享规范
