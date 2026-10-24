# 待审核列表 (PendingReview)

## 核心用户故事

> 作为教师，我希望查看待审核的错题列表，点击某条打开详情抽屉进行逐条审核。

## 功能名称和一句话概括

待审核列表：教师按科目查看待审核错题条目，点击卡片打开 ReviewDetail 抽屉进行逐条确认/退回。

## 补充约束

- 只返回教师所负责科目的数据
- 科目过滤：请求参数与教师科目的交集
- pending-items 返回条目级别详情（含缩略图）
- 前端使用 ReviewQueueCard 组件展示每条待审核项（学生、学科、年级、AI 错因与“审核”入口）
- 点击卡片打开 ReviewDetail 抽屉（BaseDrawer）
- 已移除批量审核（BatchReviewList）组件

## 关键验收条件摘要

1. [x] 未分配科目的教师返回空列表
2. [x] 科目过滤仅返回教师有权限的科目
3. [x] 请求了无权限的科目时返回空结果
4. [x] pending-items 仅返回 PendingReview 状态的条目
5. [x] 前端 RecordList.vue 的"待审核"标签页使用 ReviewQueueCard 展示
6. [x] 点击 ReviewQueueCard 打开 ReviewDetail 弹窗
7. [ ] Mistake Service 不可用返回 502

## 明确列出"范围外"

- 不使用批量审核（BatchReviewList 已移除）
- 不处理分页在 gRPC 层的实现（pending-items 在内存中分页）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
