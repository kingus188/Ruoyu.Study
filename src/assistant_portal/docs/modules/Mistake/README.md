# Mistake 模块（助教侧）

> 共享逻辑文档（端点清单、设计、UT 策略）见 [ruoyu.common BFF 共享库文档](../../../../../services/ruoyu.common/docs/bff-shared/README.md)。本文档只记录助教侧特有逻辑。

## 助教侧职责

助教（assistant）是介于教师与学生之间的辅助角色，功能对齐教师端审核 + 学生端上传：

| 能力 | 共享库来源 | 助教侧差异 |
|------|-----------|-----------|
| 错题上传（图片上传 + 上传记录管理） | [MistakeUploadBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeUploadBff.md) | 助教通过 `targetStudentId` 输入框指定目标学生（替代学生端的 `selectedStudent` 对象选择器） |
| 错题审核（pending-items / review-item / return） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 助教通过 `assistant_subjects` 表绑定授权科目（与教师 `teacher_subjects` 实现模式一致） |
| 错题查看（list / get） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | 按助教授权科目过滤 |
| 重新分析（reanalyze） | [MistakeReviewBff.Shared](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md) | `studentId` 来自 `targetStudentId`（非 `selectedStudent.id`） |

## 助教侧关键差异

1. **目标学生 ID 来源**：助教端 `useAuth` 中 `selectedStudent` 恒为 null（助教不绑定单个学生），所有需要 `studentId` 的端点调用必须使用 `targetStudentId`（手动输入文本框）。
   - 上传端点：`UploadZone.vue` / `AppendImages.vue` 使用 `targetStudentId`
   - 上传记录管理端点：`UploadRecordDetail.vue` 使用 `targetStudentId`
   - 重新分析端点：`ReviewDetail.vue` / `RecordDetail.vue` 使用 `targetStudentId`
   - 列表查询：`loadPendingItems` / `loadMistakeRecords` 应传 `targetStudentId` 进行学生筛选

2. **绑定科目**：`AssistantSubjectResolver` 查询 `assistant_subjects` 表返回当前助教授权的科目列表，与教师端 `TeacherSubjectResolver` 实现模式完全一致。

3. **ReviewerId 从 JWT 提取**：与教师一致，`User.FindFirst(ClaimTypes.NameIdentifier)`。

4. **独立数据库**：使用独立的 `AssistantDbService`，完全解耦教师数据库。

## 前端 tab 结构

助教端 RecordList 包含 4 个 tab：

| Tab | value | 用途 | 调用端点 |
|-----|-------|------|---------|
| 错题上传 | `upload` | 助教代学生上传错题图片 | `/api/image/upload-part` + `/api/image/upload` + `/api/image/check-images` |
| 上传记录 | `uploads` | 管理已上传记录（追加/删除/重提） | `/api/pending/list` + `/api/pending/batch-status` + `/api/upload-record/*` |
| 待审核 | `pending` | 助教审核错题（复用教师端 ReviewDetail） | `/api/mistake/pending-items` + 11 个审核端点 |
| 错题本 | `mistake` | 查看已审核错题（复用教师端 RecordDetail + AI 重新分析） | `/api/mistake/list` + `/api/mistake/{id}` + reanalyze |

## 待修复事项（本轮）

### P0 BUG — AI 重分析 studentId 缺失

**问题**：`ReviewDetail.vue:451-454` 和 `RecordDetail.vue` 中 AI 重分析调用使用 `selectedStudent.value?.id`，但助教端 `useAuth` 中 `selectedStudent` 恒为 null，导致后端必返回 400 `"缺少学生ID"`。

**修复**：改用 `targetStudentId.value`。详见 [Design.md](./Design.md)。

### P1 功能缺失 — 上传记录管理 UI

**问题**：助教端仅接入 4 个图片上传端点，7 个上传记录管理端点完全未接入。`AppendImages.vue` 是孤儿组件（无任何 import）。

**修复**：新建 `UploadRecordDetail.vue` + 改造 `RecordList.vue` 新增 `uploads` tab + 激活 `AppendImages.vue`。详见 [Design.md](./Design.md)。

### P1 功能缺失 — 列表查询未传 studentId

**问题**：`loadMistakeRecords` 使用 `selectedStudent.value?.id`（恒为 null），而后端 `GET /api/mistake/list` 强制要求 `studentId` 非空，导致错题本 tab 始终加载失败。`loadPendingItems` 调用的 `pending-items` 是审核队列，不需要 studentId。

**修复**：`loadMistakeRecords` 改用 `targetStudentId.value`，为空时提示"请先输入学生 ID"。

## 实现状态

- [x] 共享库创建（MistakeReviewBff.Shared + MistakeUploadBff.Shared + GrpcClients）
- [x] teacher_portal 重构（移除 MistakeController，引用 MistakeReviewBff.Shared）
- [x] user_portal 重构（移除 ImageController + UploadRecordController，引用 MistakeUploadBff.Shared）
- [x] assistant_portal 后端集成（引用两个共享库，实现 AssistantSubjectResolver）
- [x] assistant_portal AuthController（6 端点）
- [x] assistant_portal AdminController（13 端点）
- [x] assistant_portal 前端 - 上传 tab（UploadZone + targetStudentId）
- [ ] assistant_portal 前端 - 上传记录 tab（本轮修复：新建 UploadRecordDetail.vue + 改造 RecordList.vue）
- [ ] assistant_portal 前端 - AI 重分析 studentId 修复（本轮修复）
- [ ] assistant_portal 前端 - 列表查询传 studentId（本轮修复）
- [x] assistant_portal 前端 - 待审核 tab（复用教师端 ReviewDetail）
- [x] assistant_portal 前端 - 错题本 tab（复用教师端 RecordDetail + AI 重新分析）

## 不实现的端点

- 学生端 MistakeController（list/get/delete Confirmed 错题）— 助教用教师端 list/get 即可
