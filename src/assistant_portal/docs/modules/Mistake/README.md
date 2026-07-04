# Mistake 模块（助教侧）

## 模块清单

| 子模块 | 共享库来源 | 助教侧差异 |
|--------|-----------|-----------|
| 错题上传（图片上传 + 上传记录管理） | MistakeUploadBff.Shared | 无差异，直接复用 |
| 错题审核（pending-items / review-item / return） | MistakeReviewBff.Shared | 助教不绑定科目，ISubjectResolver 返回全部 |
| 错题查看（list / get） | MistakeReviewBff.Shared | 无科目过滤，返回全部科目的 Confirmed 错题 |
| 重新分析（reanalyze） | MistakeReviewBff.Shared | ReviewerId 从 JWT 提取，与教师一致 |

## 端点清单（复用自共享库）

### 错题审核与查看（MistakeReviewBff.Shared）

| 方法 | 路径 | 用途 |
|------|------|------|
| GET | `/api/mistake/pending-items` | 待审核错题条目分页 |
| GET | `/api/mistake/pending-reviews` | 待审核上传列表 |
| GET | `/api/mistake/review-detail/{sourceUploadId}` | 审核详情 |
| POST | `/api/mistake/review-item` | 审核单条错题（确认/退回） |
| POST | `/api/mistake/add-item` | 手动补录错题 |
| GET | `/api/mistake/list` | 学生错题列表 |
| GET | `/api/mistake/{id}` | 错题详情 |
| POST | `/api/mistake/{id}/reanalyze` | 重新分析 |
| GET | `/api/mistake/reanalyze/jobs` | 批量查询 Job |
| GET | `/api/mistake/reanalyze/active-jobs` | 活跃 Job |
| POST | `/api/mistake/{id}/return` | 退回错题 |

### 错题上传（MistakeUploadBff.Shared）

| 方法 | 路径 | 用途 |
|------|------|------|
| POST | `/api/image/upload-part` | 上传单张图片 |
| POST | `/api/image/upload` | 提交上传（组装 + 去重） |
| POST | `/api/image/check-images` | 图片去重预检 |
| GET | `/api/image` | 图片代理（预签名 URL） |
| GET | `/api/pending/list` | 学生待处理列表 |
| POST | `/api/pending/batch-status` | 批量状态查询 |
| GET | `/api/upload-record/list` | 上传记录分页 |
| GET | `/api/upload-record/{id}` | 上传记录详情 |
| DELETE | `/api/upload-record/{id}/image/{imageIndex}` | 删除记录中的单张图 |
| DELETE | `/api/upload-record/{id}` | 删除上传记录 |
| POST | `/api/upload-record/{id}/append-images` | 追加图片 |
| POST | `/api/upload-record/{id}/resubmit` | 重新提交（Returned → Pending） |

## 助教侧关键差异

1. **绑定科目**：`AssistantSubjectResolver` 查询 `assistant_subjects` 表返回当前助教授权的科目列表，与教师端 `TeacherSubjectResolver` 实现模式完全一致
2. **ReviewerId 从 JWT 提取**：与教师一致，`User.FindFirst(ClaimTypes.NameIdentifier)`
3. **不调用 TeacherDbService**：完全解耦教师数据库，使用独立的 `AssistantDbService`

## 不实现的端点

- 学生端 MistakeController（list/get/delete Confirmed 错题）— 助教用教师端 list/get 即可
- Auth 相关端点 — 后续 Auth 模块实现

## 实现状态

- [x] 共享库创建（MistakeReviewBff.Shared + MistakeUploadBff.Shared + GrpcClients）
- [x] teacher_portal 重构（移除 MistakeController，引用 MistakeReviewBff.Shared，实现 TeacherSubjectResolver）
- [x] user_portal 重构（移除 ImageController + UploadRecordController，引用 MistakeUploadBff.Shared）
- [x] assistant_portal 集成（引用两个共享库，实现 AssistantSubjectResolver 查询 assistant_subjects 表，配置 JWT + gRPC Client + DbContext）
- [x] assistant_portal AuthController（登录/回调/me/sso/check-assistant）
- [x] assistant_portal AdminController（助教 CRUD + 学科 CRUD）
- [x] assistant_portal 前端（复制教师端 Mistake 组件 + 学生端上传组件）
