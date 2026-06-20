# 审核详情 (ReviewDetail)

## 核心用户故事

> 作为教师，我希望在待审核列表中点击某条错题，打开详情抽屉查看图片、错误根因、科目和年级，并做出单条确认或驳回操作。

## 功能名称和一句话概括

审核详情：逐条审核错题，查看图片和 AI 分析的错误根因，编辑科目/年级后确认或驳回。

## 补充约束

- 需要 Bearer Token 认证
- 返回信息包含源图片区域和边界框
- 前端使用 BaseDrawer 组件展示详情
- 支持图片导航（上一张/下一张）和缩略图条
- 错误根因（root_cause）由 AI 生成，教师可编辑
- 科目和年级使用下拉选择器编辑

## 关键验收条件摘要

1. [x] 按错题 ID 获取单条详情（GET /api/mistake/{id}）
2. [x] 逐条确认（POST /api/mistake/review-item, reviewStatus=2）
3. [x] 逐条驳回（POST /api/mistake/review-item, reviewStatus=3）
4. [x] 前端 ReviewDetail.vue 抽屉组件，含图片、根因、科目/年级编辑、确认/驳回按钮
5. [ ] Mistake Service 不可用返回 502

## 明确列出"范围外"

- 不使用批量审核（batch-review 已从前端移除）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
