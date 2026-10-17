# 上传记录管理 — 详细需求规格 (SPEC)

> **共享库文档引用**：本模块的端点清单（8 个 UploadRecord 端点 + 3 个 ImageUpload 端点）、DTO、三段上传协议、SHA-256 去重、僵尸条目清理等设计由共享库 `Ruoyu.Study.MistakeUploadBff.Shared` 提供，单一事实源位于 [common BFF 共享库文档 — MistakeUploadBff](../../../../../ruoyu.common/docs/bff-shared/MistakeUploadBff.md)。本文档仅保留 user_portal 视角的验收标准与适配说明，端点实现位于共享库，不在 user_portal 本地 backend 中。

## 功能概述和用户故事

作为学生用户，我希望管理我的上传记录，以便查看处理状态、补充图片和删除不需要的记录。

补充约束：上传记录作为"图片容器"，不携带学科/年级/分类属性。

## 功能要求清单

- [ ] FR-01：查询待处理列表（按状态排序）
- [ ] FR-02：查询上传记录列表（支持分页和 category 筛选）
- [ ] FR-03：查询上传记录详情
- [ ] FR-04：删除上传记录（含 OSS 文件清理）
- [ ] FR-05：从记录中删除单张图片
- [ ] FR-06：追加图片到记录
- [ ] FR-07：再次提交已退回的上传记录
- [ ] FR-08：批量查询上传记录状态
- [ ] FR-09：详情页前校验记录存在性
- [ ] FR-10：上传记录详情/列表响应包含 `returnReason` 字段（来自 student 服务 `image_upload_record.return_reason`，可空）；前端在记录状态为 `returned` 时展示 `returnReason` 而非 `comments`，避免把退回原因与错题根因混淆

## 详细的验收标准

### AC-FR-01：待处理列表

- **Given** studentId 非空
- **When** 调用 GET /api/pending/list?studentId={id}
- **Then** 返回 200，按状态排序（returned→failed→pending→processing），每条含 thumbnailUrl

- **Given** studentId 为空或学生不属于当前账户
- **When** 调用 GET /api/pending/list
- **Then** 返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)）

### AC-FR-02：上传记录列表

- **Given** studentId 非空，category=pending
- **When** 调用 GET /api/upload-record/list?studentId={id}&category=pending
- **Then** 合并 pending/processing/failed 三种状态的记录

- **Given** studentId 非空，无 category
- **When** 调用 GET /api/upload-record/list?studentId={id}
- **Then** 查询所有状态的记录

### AC-FR-03：上传记录详情

- **Given** 记录 ID 和 studentId 非空，记录存在
- **When** 调用 GET /api/upload-record/{id}?studentId={id}
- **Then** 返回 200，包含完整记录信息

- **Given** 记录不存在
- **When** 调用 GET /api/upload-record/{id}
- **Then** 返回 200，success=false，"记录不存在"

### AC-FR-04：删除上传记录

- **Given** 记录存在且未被锁定
- **When** 调用 DELETE /api/upload-record/{id}?studentId={id}
- **Then** 返回 200，success=true，"删除成功"，同时删除 OSS 文件

- **Given** 记录已锁定
- **When** 调用 DELETE /api/upload-record/{id}
- **Then** 返回 200，success=false，"记录已锁定，无法删除"

- **Given** 记录不存在
- **When** 调用 DELETE /api/upload-record/{id}
- **Then** 返回 200，success=false，"记录不存在或无权操作"

### AC-FR-05：删除单张图片

- **Given** 记录状态为 returned，记录和图片索引存在
- **When** 调用 DELETE /api/upload-record/{id}/image/{imageIndex}?studentId={id}
- **Then** 返回 200，包含 success、message、recordDeleted、imageCount

- **Given** 记录状态为 pending/processing/completed
- **When** 用户在详情界面查看图片
- **Then** 不显示删除按钮，不允许删除图片

- **Given** 删除后记录无图片
- **When** 删除最后一张图片
- **Then** recordDeleted=true，记录自动删除

### AC-FR-06：追加图片

- **Given** 记录状态为 returned，partIds 非空且格式合法
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200，包含 success、imageCount、duplicates

- **Given** 记录状态为 pending/processing/completed
- **When** 用户在详情界面查看
- **Then** 不显示追加图片按钮，不允许追加图片

- **Given** 记录不存在
- **When** 调用 POST /api/upload-record/{id}/append-images
- **Then** 返回 200，success=false，"记录不存在或无权操作"

### AC-FR-07：再次提交

- **Given** 记录状态为 returned，记录存在且归属当前 studentId
- **When** 调用 POST /api/upload-record/{id}/resubmit?studentId={id}
- **Then** 返回 200，success=true，记录状态被重置为 pending，并重新进入分析队列
- **注意**：仅在 `displayRecord.status === 'returned'` 时前端显示"再次提交"按钮

- **Given** 记录状态不是 returned（如 pending/processing/completed）
- **When** 调用 POST /api/upload-record/{id}/resubmit?studentId={id}
- **Then** 返回 200，success=false，"记录状态不允许再次提交"

- **Given** 记录不存在
- **When** 调用 POST /api/upload-record/{id}/resubmit?studentId={id}
- **Then** 返回 200，success=false，"记录不存在或无权操作"

- **Given** studentId 为空或学生不属于当前账户
- **When** 调用 POST /api/upload-record/{id}/resubmit
- **Then** 返回 403 `STUDENT_FORBIDDEN`（见[学生归属校验](../../../api.md#学生归属校验)）

- **Given** Student Service 不可用
- **When** 调用 POST /api/upload-record/{id}/resubmit
- **Then** 返回 502

### AC-FR-08：批量查询上传记录状态

- **Given** 学生有多个 pending/processing 状态的上传记录
- **When** 前端调用 POST /api/pending/batch-status，body `{ ids: [...] }`
- **Then** 返回 200，success=true，data 为数组，每项含 id、exists（bool）、status（string \| null）
- **Given** 记录已被消费/删除
- **When** 该 ID 在 batch-status 结果中
- **Then** exists=false，status=null
- **Given** 调用方未登录或缺少 studentId
- **When** 前端调用 POST /api/pending/batch-status
- **Then** 返回 401 或 400

### AC-FR-09：详情页前校验记录存在性

- **Given** 学生点击已处理完成的记录
- **When** 前端调用 GET /api/upload-record/{id} 返回 success=false
- **Then** 前端显示 toast 提示"该记录已被处理完成"
- **And** 前端将该记录从列表中移除
- **And** 前端关闭详情抽屉
- **And** totalCount 减 1

### AC-FR-10：退回记录展示退回原因

- **Given** 记录状态为 `returned` 且 `returnReason` 非空
- **When** 前端渲染记录卡片 / 记录详情
- **Then** 展示 `returnReason`（教师退回原因），**不**展示 `comments`（避免与错题根因混淆）

- **Given** 记录状态为 `returned` 但 `returnReason` 为空（历史数据）
- **When** 前端渲染记录卡片 / 记录详情
- **Then** 回退展示兜底文案"教师已退回此记录，请重新上传"，不展示 `comments`

- **Given** 记录状态非 `returned`
- **When** 前端渲染记录卡片 / 记录详情
- **Then** `returnReason` 不展示（即使有值）

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 所有接口需要认证 |
| 可靠性 | Student Service 不可用时返回 502 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 已有测试覆盖：UploadRecordControllerTests.cs（list/get/delete/append-images/resubmit 等 30+ 用例）
