# Mistake 模块（助教侧）

> 共享逻辑文档（端点清单、设计、UT 策略）见 [ruoyu.common BFF 共享库文档](../../../../ruoyu.common/docs/bff-shared/README.md)。本文档只记录助教侧特有逻辑。

## 助教侧职责

助教（assistant）是介于教师与学生之间的辅助角色，功能对齐教师端审核 + 学生端上传：

| 能力 | 共享库来源 | 助教侧差异 |
|------|-----------|-----------|
| 错题上传（图片上传 + 上传记录管理） | [MistakeUploadBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md) | 与学生端一致：从 `/api/auth/me` 返回的 `students` 列表派生 `selectedStudent`，通过共享 StudentSelector 选学生 |
| 错题审核（pending-items / review-item / return） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 助教通过 `assistant_subjects` 表绑定授权科目（与教师 `teacher_subjects` 实现模式一致） |
| 错题查看（list / get） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 按助教授权科目过滤 |
| 重新分析（reanalyze） | [MistakeReviewBff.Shared](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | `studentId` 来自 `useStudentContext().currentStudentId`（与 user_portal 一致） |

## 助教侧关键差异

1. **学生 ID 来源**：助教端 `useAuth` 已统一为学生选择器模式，与学生端一致——从 `/api/auth/me` 返回的 `students` 列表派生 `selectedStudent`，通过共享 StudentSelector 选学生，`currentStudentId` 取自 `selectedStudent.value?.id`。
   - 上传端点：`UploadZone.vue` / `AppendImages.vue` 使用 `useStudentContext().currentStudentId`
   - 上传记录管理端点：共享 `UploadRecordDetail.vue` 使用 `useStudentContext().currentStudentId`
   - 重新分析端点：`ReviewDetail.vue` / `RecordDetail.vue` 使用 `useStudentContext().currentStudentId`
   - 列表查询：`loadPendingItems` / `loadMistakeRecords` / `loadUploadRecords` 通过 `useStudentContext().currentStudentId` 进行学生筛选
   - **空学生 ID 校验**：所有需要 `studentId` 的请求前需校验 `currentStudentId` 非空，为空时 toast 提示"请先选择学生"并终止请求

2. **绑定科目**：`AssistantSubjectResolver` 查询 `assistant_subjects` 表返回当前助教授权的科目列表，与教师端 `TeacherSubjectResolver` 实现模式完全一致。

3. **ReviewerId 从 JWT 提取**：与教师一致，`User.FindFirst(ClaimTypes.NameIdentifier)`。

4. **独立数据库**：使用独立的 `AssistantDbService`，完全解耦教师数据库。

5. **助教身份校验**：共享错题审核与上传端点（匿名 `GET /api/image` 除外）只对 `assistant_accounts` 中按用户 ID 登记的在职助教开放，由 `Program.cs` 注册的共享 `StaffPortalAuthorizationFilter` 经 `AssistantRoleStore` 在每次请求时校验；教师令牌和学生令牌在本 Portal 上同样被拒绝。详见 [教职 Portal 的共享错题端点授权](../../../../ruoyu.common/docs/authentication.md#教职-portal-的共享错题端点授权)。

## 前端 tab 结构

助教端 RecordList 包含 4 个 tab：

| Tab | value | 用途 | 调用端点 |
|-----|-------|------|---------|
| 错题上传 | `upload` | 助教代学生上传错题图片 | `/api/image/upload-part` + `/api/image/upload` + `/api/image/check-images` |
| 上传记录 | `uploads` | 管理已上传记录（追加/删除/重提） | `/api/pending/list` + `/api/pending/batch-status` + `/api/upload-record/*` |
| 待审核 | `pending` | 助教审核错题（复用教师端 ReviewDetail） | `/api/mistake/pending-items` + 11 个审核端点 |
| 错题本 | `mistake` | 查看已审核错题（复用教师端 RecordDetail + AI 重新分析） | `/api/mistake/list` + `/api/mistake/{id}` + reanalyze |

## 实现状态

- [x] 共享库创建（MistakeReviewBff.Shared + MistakeUploadBff.Shared + GrpcClients）
- [x] teacher_portal 重构（移除 MistakeController，引用 MistakeReviewBff.Shared）
- [x] user_portal 重构（移除 ImageController + UploadRecordController，引用 MistakeUploadBff.Shared）
- [x] assistant_portal 后端集成（引用两个共享库，实现 AssistantSubjectResolver）
- [x] assistant_portal AuthController（6 端点）
- [x] assistant_portal AdminController（13 端点）
- [x] assistant_portal 前端 - 上传 tab（UploadZone + 学生选择器）
- [x] assistant_portal 前端 - 上传记录 tab（共享 UploadRecordDetail.vue）
- [x] assistant_portal 前端 - AI 重分析 studentId 来源统一（useStudentContext）
- [x] assistant_portal 前端 - 列表查询传 studentId（useStudentContext + 空学生 ID 提示）
- [x] assistant_portal 前端 - 待审核 tab（复用教师端 ReviewDetail）
- [x] assistant_portal 前端 - 错题本 tab（复用教师端 RecordDetail + AI 重新分析）

## 不实现的端点

- 学生端 MistakeController（list/get/delete Confirmed 错题）— 助教用教师端 list/get 即可
