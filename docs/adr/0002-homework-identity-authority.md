---
status: accepted
date: 2026-07-30
---

# Homework 学生与教师身份的权威来源（PD-006 方案 A）

## Status

已批准（PD-006 方案 A 落地）。

## Context

PD-006 讨论了 Homework 列表、详情、提交和打卡的学生身份权威来源。原实现中，User Portal 的 Homework BFF 只做 `[Authorize]`，继续信任客户端传入的 `studentId`，没有验证当前认证 Account 是否允许访问该 Student。教师侧接口也只要求登录，没有可靠地验证 Teacher 身份、教师管辖学生、教师学科权限和任务归属。

## Decision

落实 PD-006 方案 A：

- **User Portal 承担学生授权边界**：从 JWT `NameIdentifier`/`sub` 获取 Account ID，通过 `IStudentInfoFetcher` 取得该 Account 允许访问的 Student 集合，校验客户端选择的 `studentId` 属于该集合。通过后再向 Homework 注入经过验证的 `studentId`。客户端 `studentId` 只是"选择目标"，不能作为身份权威。
- **Homework 服务继续作为受信任内部服务**：不直接验证 JWT，由 Portal BFF 承担外部身份与授权边界。
- **Teacher Portal 承担教师授权边界**：从当前认证 Account 解析 Teacher 业务身份（`TeacherDbService`）、允许管理的学生（`IStudentInfoFetcher`）和授权学科（`ISubjectResolver`）。所有教师侧 Homework 操作必须验证 Teacher 身份和任务归属。
- **服务端注入 teacherId**：创建打卡任务时 `teacherId` 只能由 BFF 从 JWT claims 注入，忽略或覆盖客户端传入值。查询学生进度前验证任务属于当前教师。
- **真实链路**：
  1. Teacher Portal BFF 验证 JWT、Teacher 身份、学科和学生权限；
  2. BFF 从 claims（`ClaimTypes.NameIdentifier` / `sub`）获取 teacherId；
  3. BFF 构造新的 canonical body/query 注入 teacherId；
  4. Homework 服务**不验证用户 JWT**，只信任内部 BFF 注入值。
- **教师打卡任务列表**：新增 `GET /api/admin/homework/teacher/periodic-tasks`，由 BFF 注入 `teacherId`，前端不再依赖按 `studentId` 过滤的 `/api/homework` 列表（避免教师刷新后为空）。

## Consequences

- 客户端无法通过伪造 `studentId` 操作其他学生的 Homework（由 BFF 从 Account → Student 映射校验，有实际防绕过测试支撑）。
- 非教师或无权限教师不能创建、查看他人打卡任务。
- 教师刷新页面后仍能看到自己的打卡任务。
- Homework 服务错误码改为结构化 `HomeworkValidationException.ErrorCode`（HOMEWORK_* 系列），端点不再依赖解析异常消息字符串决定 HTTP 状态。
- DailySubmit 服务端强制图片至少一张、最多九张，并校验时区偏移范围（-720 到 +840 分钟）。
- 日历查询必须校验 `homework.StudentId` 与请求 `studentId` 匹配。
- **JSON 大小写重复字段防绕过**：BFF 不再修改/转发原始 JsonObject，而是解析为规范 DTO 后重新构造全新的 outbound JSON。outbound 中每个逻辑字段只出现一次（统一 camelCase）。同一逻辑字段以多种大小写形式出现且值冲突时返回 400 `HOMEWORK_INVALID_REQUEST`。`teacherId` 完全来自当前认证 claims，客户端值不影响下游。
- **教师打卡任务批次契约**：引入稳定 `batch_id` 列。一次教师指派 = 一个任务批次（一个 `batch_id`），而不是"一名学生 = 一个列表项"。教师列表按批次分页和计数。新数据按 `batch_id` 聚合；旧数据（`batch_id` 为 NULL）按 `(teacher_id, title, subject, start_date, period_days)` 兼容聚合，**subject 必须参与聚合签名**，避免不同学科的旧任务被错误合并，且不得静默丢失旧任务。
- **User Portal query 参数保留**：`BuildVerifiedQuery` 从原始 `Request.Query` 构建新 query，移除所有大小写形式的 `studentId`，注入唯一的 verifiedStudentId，保留其他合法参数（subject/status/page/size 及多值参数）并正确 URL encode。
