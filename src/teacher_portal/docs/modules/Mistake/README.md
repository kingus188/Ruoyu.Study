# Mistake 模块（教师侧）

> 共享逻辑文档（端点清单、DTO、ISubjectResolver 接口、UT 策略）见 [ruoyu.common BFF 共享库文档](../../../../../services/ruoyu.common/docs/bff-shared/README.md)。本文档只记录教师侧特有逻辑。

## 教师侧职责

教师（teacher）是错题审核的主力角色，引用 `Ruoyu.Study.MistakeReviewBff.Shared` 共享库提供错题审核、查看、重新分析等 11 个端点：

| 能力 | 共享库来源 | 教师侧差异 |
|------|-----------|-----------|
| 错题审核（pending-items / review-item / return） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 通过 `TeacherSubjectResolver` 查 `teacher_subjects` 表返回教师授权科目 |
| 错题查看（list / get） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 按教师授权科目过滤；前端科目选择器为单选 |
| 重新分析（reanalyze） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | `studentId` 来自 `selectedStudent.value?.id`（学生选择器） |
| 手动补录（add-item） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 教师为指定学生补录错题 |

## 教师侧关键差异

1. **TeacherSubjectResolver**：实现 `ISubjectResolver` 接口，查询 `teacher_subjects` 表返回当前教师授权的科目列表。与 `AssistantSubjectResolver` 实现模式一致，仅数据源不同（`teacher_subjects` vs `assistant_subjects`）。
   - 路径：`backend/TeacherWebApi/Subjects/TeacherSubjectResolver.cs`

2. **selectedStudent 学生选择器**：教师端 `useAuth` 中 `selectedStudent` 是对象选择器（教师可切换查看不同学生），所有需要 `studentId` 的端点调用使用 `selectedStudent.value?.id`：
   - 重新分析端点：`ReviewDetail.vue` / `RecordDetail.vue` 使用 `selectedStudent.value?.id`
   - 错题列表查询：`RecordList.vue` 的 `loadMistakeRecords` 携带 `studentId`
   - 待审核列表：`loadPendingItems` 按教师授权科目过滤，不强制传 studentId

3. **ReviewerId 从 JWT 提取**：`User.FindFirst(ClaimTypes.NameIdentifier)`，与助教端一致。

4. **独立数据库**：使用独立的 `TeacherDbContext` / `TeacherDbService`，与助教端 `AssistantDbService` 完全解耦。

## 本地 Controller 清单（教师侧特有）

teacher_portal 除引用 `MistakeReviewBff.Shared` 共享库外，仍保留以下本地 Controller：

| Controller | 职责 | 状态 |
|-----------|------|------|
| AuthController | 短信登录 / SSO 回调 / 获取当前用户 / 校验教师 | 保留 |
| TeacherController | 教师管理（admin） | 保留 |
| AdminController | Admin API（API Key 鉴权） | 保留 |
| StudentController | SetDefaultStudent | 保留 |
| EnumOptionsController | 枚举选项 | 保留 |
| ImageController | 图片代理（GET /api/image） | ⚠️ 待收敛到共享库 |

### ImageController 待收敛到共享库

teacher_portal 仍保留本地 `backend/TeacherWebApi/Controllers/ImageController.cs`，与 user_portal 已迁移到 `MistakeUploadBff.Shared` 的实现重复。后续应收敛到共享库。

参考人工审核事项：[HumanReview.md HR-03](../../HumanReview.md)（ImageController 匿名访问 + 路径遍历风险）。

## 前端结构

教师端 `RecordList.vue` 包含 2 个 tab：

| Tab | 用途 | 调用端点 |
|-----|------|---------|
| 待审核 | 教师审核错题（ReviewDetail 抽屉） | `/api/mistake/pending-items` + 11 个审核端点 |
| 错题本 | 查看已审核错题（RecordDetail + AI 重新分析） | `/api/mistake/list` + `/api/mistake/{id}` + reanalyze |

前端关键 composable：

- `useAuth.ts`：认证与 `selectedStudent` 学生选择器状态管理
- `useReanalyzePolling.ts`：5 秒轮询 reanalyze Job 状态

## 详细功能文档

教师侧各端点的详细功能/规格/设计/任务/测试/约定见 [MistakeReview/](../MistakeReview/) 目录：

- [AddMistakeItem](../MistakeReview/AddMistakeItem/01-FEATURE.md) — 手动补录错题
- [CompleteReview](../MistakeReview/CompleteReview/01-FEATURE.md) — 完成审核
- [MistakeList](../MistakeReview/MistakeList/01-FEATURE.md) — 错题列表
- [PendingReview](../MistakeReview/PendingReview/01-FEATURE.md) — 待审核列表
- [ReturnMistake](../MistakeReview/ReturnMistake/01-FEATURE.md) — 退回错题
- [ReviewAction](../MistakeReview/ReviewAction/01-FEATURE.md) — 审核操作
- [ReviewDetail](../MistakeReview/ReviewDetail/01-FEATURE.md) — 审核详情

> 注意：上述子模块文档中的 `backend/Controllers/MistakeController.cs` 引用已过期，实际端点实现在共享库 `MistakeReviewController.cs`（详见 [common 共享库文档](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)）。子模块文档保留的是教师侧 BFF 数据流与前端设计说明。

## 引用关系

| Portal | 引用共享库 | 自有 Controller |
|--------|-----------|----------------|
| teacher_portal | MistakeReviewBff.Shared | AuthController, TeacherController, AdminController, StudentController, EnumOptionsController, ImageController（待收敛） |
| user_portal | MistakeUploadBff.Shared | MistakeController（学生端 list/get/delete）, AuthController |
| assistant_portal | MistakeReviewBff.Shared + MistakeUploadBff.Shared | AuthController（6 端点）, AdminController（13 端点）, EnumOptionsController |

## UT 策略

共享逻辑的 UT 在 `src/services/ruoyu.common/test/` 下对应 Tests 项目中保留一份，teacher_portal 不重复写共享逻辑 UT。详见 [UT 策略](../../../../../services/ruoyu.common/docs/bff-shared/UT-Strategy.md)。

### 教师侧本地 UT 范围

| 对象 | 范围 |
|------|------|
| AuthController | SMS 登录 / SSO 回调 / GetCurrentUser / CheckTeacher |
| TeacherController | 教师管理 |
| AdminController | Admin API |
| StudentController | SetDefaultStudent |
| EnumOptionsController | 枚举选项 |
| TeacherSubjectResolver | ISubjectResolver 实现 |
| TeacherDbService | teacher_subjects 等数据访问 |
| ImageController | 待收敛，UT 暂保留本地 |

### 共享库 UT 范围（在 common/test 下）

| Tests 项目 | 覆盖范围 |
|-----------|---------|
| MistakeReviewBff.Shared.Tests | 11 个审核端点 |

## 实现状态

- [x] 共享库创建（MistakeReviewBff.Shared + MistakeBff.GrpcClients）
- [x] teacher_portal 重构（移除 MistakeController，引用 MistakeReviewBff.Shared）
- [x] TeacherSubjectResolver 实现（查 teacher_subjects 表）
- [x] overview/Design.md 同步共享库依赖关系
- [ ] ImageController 收敛到共享库（待办，见 HumanReview HR-03）
- [ ] MistakeReview 子模块文档中 MistakeController.cs 引用清理（待办）
