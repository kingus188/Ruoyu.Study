# Mistake 模块（教师侧）

> 共享逻辑文档（端点清单、DTO、ISubjectResolver 接口、UT 策略）见 [ruoyu.common BFF 共享库文档](../../../../ruoyu.common/docs/bff-shared/README.md)。本文档只记录教师侧特有逻辑。

## 教师侧职责

教师（teacher）是错题审核的主力角色，引用 `Ruoyu.Study.MistakeReviewBff.Shared` 共享库提供错题审核、查看、重新分析等 11 个端点：

| 能力 | 共享库来源 | 教师侧差异 |
|------|-----------|-----------|
| 错题审核（review-item / return） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 通过 `TeacherSubjectResolver` 查 `teacher_subjects` 表返回教师授权科目 |
| 错题查看（list / get） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 按教师授权科目过滤；前端科目选择器为单选 |
| 重新分析（reanalyze） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | `studentId` 来自 `selectedStudent.value?.id`（学生选择器） |
| 手动补录（add-item） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 教师为指定学生补录错题 |

The archive uses the same recap as the learner portal. Teachers see the statement, student and reference answers, evidence, full solution and reviewed cause when present. Worksheet recaps require the linked student and assigned subject. The upload summary separates incorrect judgments, uncertain answers and voluntarily collected correct answers. Its pending count includes only questions in the teacher's subjects with a verified review status.

## 教师侧关键差异

1. **TeacherSubjectResolver**：实现 `ISubjectResolver` 接口，查询 `teacher_subjects` 表返回当前教师授权的科目列表。
   - 路径：`backend/TeacherWebApi/Subjects/TeacherSubjectResolver.cs`

2. **selectedStudent 学生选择器**：教师端 `useAuth` 中 `selectedStudent` 是对象选择器（教师可切换查看不同学生），所有需要 `studentId` 的端点调用使用 `selectedStudent.value?.id`：
   - 重新分析端点：`ReviewDetail.vue` / `RecordDetail.vue` 使用 `selectedStudent.value?.id`
   - 错题列表查询：`RecordList.vue` 的 `loadMistakeRecords` 携带 `studentId`
   - 待审核列表：`loadPendingItems` 按教师授权科目过滤，不强制传 studentId

3. **ReviewerId 从 JWT 提取**：`User.FindFirst(ClaimTypes.NameIdentifier)`。

4. **独立数据库**：使用独立的 `TeacherDbContext` / `TeacherDbService`。

5. **教师身份校验**：共享错题审核与上传端点（匿名 `GET /api/image` 除外）只对 `teacher_accounts` 中按用户 ID 登记的在职教师开放，由 `Program.cs` 注册的共享 `StaffPortalAuthorizationFilter` 经 `TeacherRoleStore` 在每次请求时校验，详见 [教职 Portal 的共享错题端点授权](../../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)。

## 本地 Controller 清单（教师侧特有）

teacher_portal 除引用 `MistakeReviewBff.Shared` 共享库外，仍保留以下本地 Controller：

| Controller | 职责 | 状态 |
|-----------|------|------|
| AuthController | 短信登录 / SSO 回调 / 获取当前用户 / 校验教师 | 保留 |
| ConsoleTeachersController / ConsoleMistakesController | 管理端（`/teacher/api/console/*`，ADR-0030）：教师与错题管理；原 AdminController 已删除 | 保留 |
| HomeworkController | 教师作业查询与评审代理 | 保留 |
| AdminHomeworkController | 管理侧作业代理 | 保留 |

图片上传与预览由 `MistakeUploadBff.Shared` 提供，不再保留教师端本地
`ImageController`。学生归属、教职代办与服务端逐资源核验的对照基线见
[ADR-0013](../../../../../docs/adr/0013-mistake-per-resource-authorization.md)；上游执行已随仓内服务退役（ADR-0031），本 Portal 的 BFF 边界检查（教职过滤器与科目规则）即错题面的授权边界。

## 前端结构

The selected student’s Mistakes page has two sections.

| Tab | 用途 | 调用端点 |
|-----|------|---------|
| Processing | Open the selected upload to review questions | `/api/emenda/extractions/{id}` |
| 错题本 | 查看已审核错题（RecordDetail + AI 重新分析） | `/api/mistake/list` + `/api/mistake/{id}` + reanalyze |

前端关键 composable：

- `useAuth.ts`：认证与 `selectedStudent` 学生选择器状态管理
- `useReanalyzePolling.ts`：5 秒轮询 reanalyze Job 状态

## 详细功能文档

教师侧各端点的能力文档见 [MistakeReview/](../MistakeReview/) 目录：

- [AddMistakeItem](../MistakeReview/AddMistakeItem.md) — 手动补录错题
- [MistakeList](../MistakeReview/MistakeList/01-FEATURE.md) — 错题列表
- [ReturnMistake](../MistakeReview/ReturnMistake.md) — 退回错题
- [ReviewAction](../MistakeReview/ReviewAction/01-FEATURE.md) — 审核操作
- [ReviewDetail](../MistakeReview/ReviewDetail.md) — 审核详情

`AddMistakeItem`、`ReturnMistake` 和 `ReviewDetail` 已收敛为单能力文档。其余历史六件套中对
`backend/Controllers/MistakeController.cs` 的引用已过期，当前端点实现在共享库
`MistakeReviewController.cs`；这些文档在被实质修改时再按仓库规则收敛。共享实现见
[common 共享库文档](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。

## 引用关系

| Portal | 引用共享库 | 自有 Controller |
|--------|-----------|----------------|
| teacher_portal | MistakeReviewBff.Shared + MistakeUploadBff.Shared | AuthController, Console*Controller, HomeworkController, AdminHomeworkController |
| user_portal | MistakeUploadBff.Shared | MistakeController（学生端 list/get/delete）, AuthController |

## UT 策略

共享逻辑的 UT 在 `src/ruoyu.common/test/` 下对应 Tests 项目中保留一份，teacher_portal 不重复写共享逻辑 UT。详见 [UT 策略](../../../../ruoyu.common/docs/bff-shared/UT-Strategy.md)。

### 教师侧本地 UT 范围

| 对象 | 范围 |
|------|------|
| AuthController | SMS 登录 / SSO 回调 / GetCurrentUser / CheckTeacher |
| Console*Controller | 管理端 API（`ConsoleTeacherTests`） |
| HomeworkController / AdminHomeworkController | Homework HTTP 代理与身份注入 |
| TeacherSubjectResolver | `ISubjectResolver` 实现 |
| TeacherDbService | teacher_subjects 等数据访问 |

### 共享库 UT 范围（在 common/test 下）

| Tests 项目 | 覆盖范围 |
|-----------|---------|
| MistakeReviewBff.Shared.Tests | 11 个审核端点 |

## 实现状态

- [x] 共享库创建（MistakeReviewBff.Shared + MistakeBff.HttpClients）
- [x] teacher_portal 重构（移除 MistakeController，引用 MistakeReviewBff.Shared）
- [x] TeacherSubjectResolver 实现（查 teacher_subjects 表）
- [x] overview/Design.md 同步共享库依赖关系
- [x] ImageController 收敛到 MistakeUploadBff.Shared
- [ ] 其余 MistakeReview 历史六件套在触及时清理过期的 MistakeController.cs 引用
