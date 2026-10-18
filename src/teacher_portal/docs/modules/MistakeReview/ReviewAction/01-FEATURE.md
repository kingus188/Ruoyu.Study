# 审核操作 (ReviewAction)

## 核心用户故事

> 作为教师，我希望确认或退回错题条目，以便完成审核流程。

## 功能名称和一句话概括

审核操作：教师通过 ReviewDetail 逐条审核错题条目，进行确认或退回。

## 补充约束

- 教师点击待审核条目 → 打开 ReviewDetail 抽屉 → 查看完整图片、AI 生成的 root_cause（可编辑）、科目/年级（可编辑）
- 确认（reviewStatus=2）：审核通过，触发图片迁移和上传记录清理
- 退回（reviewStatus=3）：审核退回，迁移回原位置并创建退回记录
- 调用 POST /api/mistake/review-item 完成单条审核
- 需要 Bearer Token 认证，从 JWT 获取 reviewerId

## 关键验收条件摘要

1. [ ] reviewStatus 只能为 2（确认）或 3（退回）
2. [ ] 单条审核成功返回 success=true
3. [ ] 确认后调用 Student Service 清理上传记录
4. [ ] 退回后迁移回原位置并创建退回记录
5. [ ] Student Service 调用失败不阻塞主流程
6. [ ] Mistake Service 不可用返回 502

## 明确列出"范围外"

- 不处理审核状态为 1（待审核）或 4 以上的值
- 科目权限校验不在本功能内定义：教师只能审核错题当前科目在其授权科目内的错题，改科目也只能改到授权科目内（见 [03-DESIGN 科目权限校验](03-DESIGN.md#科目权限校验)，IKMMZ1）
- 不支持批量审核（已移除，仅保留逐条审核）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
