---
alwaysApply: true
---
# 文档先行强制规则

本规则 alwaysApply，任何任务都必须遵循。

## 核心铁律

**改代码之前，必须先改文档。文档未更新前，禁止直接修改实现代码。**

## 执行顺序（必须严格按此）

1. **读文档** → 理解当前状态和需求
2. **更新正式文档** → 在改代码前，先更新 docs 中受影响的正式文档（02-SPEC、03-DESIGN、05-TESTS 等）
3. **改代码** → 文档已更新后，才能修改代码
4. **回写文档** → 代码变更后，确认文档与代码一致

## 什么算"正式文档"

- `docs/modules/` 和 `docs/Integration/` 下的 01-06 六件套
- `docs/overview/` 下的总览文档
- `docs/database/` 下的数据库事实
- `docs/development/` 下的开发验证文档

## 什么不算"正式文档"（不替代正式文档更新）

- `docs/HumanReview.md` — 仅记录需人工介入的事项
- `docs/AgentExecutionAudit.md` — 过程产物，需收敛到 HumanReview.md
- 任何审计/审阅类过程文件

## 常见违反场景（禁止）

| 场景 | 正确做法 |
|------|---------|
| 发现 bug 直接改代码 | 先在 02-SPEC 或 05-TESTS 中记录问题和预期行为，再改代码 |
| 补 UT 直接写测试文件 | 先更新 05-TESTS.md 记录新增测试场景，再写测试代码 |
| 修复参数校验直接改 controller | 先更新 02-SPEC/03-DESIGN 记录校验规则，再改代码 |
| 重构代码直接改 | 先更新 03-DESIGN 记录新设计，再改代码 |

## 审计文件收敛

- 旧的 `AgentExecutionAudit.md`、`AgentReviewNotes.md` 等过程文件，触及时收敛到 `docs/HumanReview.md`
- 收敛后删除旧文件
- `HumanReview.md` 只保留仍需人工介入的事项，批复为空 = 禁止改代码

## 参照

- `.agent/rules/00-baseline.md` — 仓库基线
- `.agent/rules/30-backend-routing.md` — 后端任务路由
- `.agent/rules/human-review-file-policy.md` — 人工审核文件规则
- `.agent/rules/docs-structure-policy.md` — docs 结构规则
