# 图片上传提交

`UploadImagesFromStagingAsync(record, stagingPaths, clientHashes)` 从已有暂存对象创建学生上传记录（接收原始字节数组的入口 `UploadImagesAsync` 已随 gRPC 下线移除）。接口、HTTP/JSON 与图片顺序保持既有兼容，Student 拥有上传记录和去重指纹，Portal 负责已授权学生上下文与文件接入。

## Shared original intake

[ADR-0036](../../../../../../docs/adr/0036-shared-student-originals.md) covers ownership. `SharedOriginals:EnabledStudents:<index>` selects exact, canonical student IDs. The default empty list enables no new shared intake. Configure the same cohort in the Portal. Both normal intake routes (`uploads` and `uploads/by-paths`) and append must go to this Student version. For enrolled students, the service reads the actual canonical staging objects, ignores all client hashes, and registers JPEG/PNG/WebP bytes (up to 15 MiB per image). The sections below describe non-enrolled legacy intake. Do not enroll cohorts that need legacy formats, a path-based gallery without scoped signing, or a polling/handoff consumer requiring `mistakes/source-targets/` copies. That handoff cannot acquire shared keys. Existing historical records and snapshots are not migrated.

| Operation | Internal Student route and result |
|---|---|
| Attach chat image | `POST /api/students/{s}/conversations/{c}/originals`, raw JPEG/PNG/WebP with exact image `Content-Type`, at most 4,500,000 bytes, one frame, at most 8192 pixels per side and 16 million pixels. Returns `{success:true,data:{imageId,sha256,mimeType,byteLength}}`. |
| Attach without uploading bytes again | New upload records expose optional `imageEntries[].imageId`. `POST .../conversations/{c}/originals/{imageId}/from-upload/{recordId}` with no body requires an exact current upload hold for this student and image; it applies the same chat byte/decode limits and returns the chat descriptor. |
| Read / submit held chat image | `GET` at the same route plus `/{imageId}` returns original bytes (private/no-store). `POST .../{imageId}/submit` with no body returns the standard `UploadImagesResponse` envelope. `data.success=false` and the matching duplicate's `uploadRecordId` refer to an existing submission; an unattached or foreign reference returns 404. |
| Sign upload record image | `POST /api/students/{s}/uploads/{recordId}/originals/presigned-url` takes the existing `objectPath`, `size`, `expirySeconds` request. Only an exact current upload hold can be signed. Sizes: full, thumbnail, small, medium; TTL defaults to 60 seconds, capped at 300 seconds. Generic OSS signing is denied for this prefix and its variants. |
| Attach Emenda job | `POST /api/students/{s}/emenda-jobs/{job}/originals`, raw JPEG or PNG up to 15 MiB. Same descriptor plus `objectKey`; no shared-bucket read access required. `GET .../{imageId}` verifies this job's own hold and returns bytes. `DELETE .../{imageId}` idempotently releases that job's hold only, returning `{success:true}`. |

Conversation, job and image IDs are UUIDs. Portal routes require the dedicated server-only `Authorization: Bearer` key configured by both services as `SharedOriginals:PortalKey` (minimum 32 characters); use a high-entropy secret, an internal TLS origin and no redirect forwarding. Student relies on Portal to authorize the user, student and conversation, and the write capability **for this turn**. Emenda routes always require the existing ADR-0014 RS256 service JWT with `originals.hold`, even when legacy optional auth is off; the trusted caller must verify the job/student mapping. Neither an image ID, a client hash nor an OSS path is a credential. Do not expose Student's internal APIs directly. Rollback after enrollment requires a compatible reader; preserve the key, metadata and existing holds.

Student serializes registration and submission per student in PostgreSQL. Exact `(student_id,sha256)` identifies `uploads/originals/{sha256(UTF8(studentId))}/{sha256}.{jpg|png|webp}`, with lowercase hex digests. A missing, never-registered key may be written, then bytes are verified before the metadata/hold transaction commits. An existing key is verified, never overwritten. Failed or ambiguous commits can leave a retained object; repeat attachment with the same bytes and owner. A missing or corrupt registered object fails closed. Repeated callback submission checks current records, not chat or job holds. The upload hold and record commit together; removing a record or replacing a path does not remove any other holder or delete the original. Soft-cleared conversations retain holds. There is no automatic orphan or physical original GC, migration, or job-wide release. Reconciliation and backup/restore must cover both PostgreSQL and the object store. A historical duplicate may still reference its legacy object; historical keys are not reinterpreted as shared keys.

## 创建与去重

图片按输入顺序计算 SHA-256。同批次重复返回 Success=false，重复项的 UploadRecordId 为 Guid.Empty；该学生历史指纹命中返回历史记录 ID（已经删除的来源记录可以为空）与创建时间。历史命中经过既有 OSS 懒验证及跨 uploads/mistakes 前缀修正，失去对象的僵尸指纹按既有规则处理。可用 clientHashes 是现有暂存优化，不视为可信来源 revision。

无重复后生成新记录 Guid、Pending 状态与 CreatedAt，把图片写入正式 uploads 目录，新 Type 默认为 mistake，生成相应 hash/student/record/index/path 指纹，并以一次 SaveChanges 原子提交 record 与 fingerprint。随后入分析队列，由分类 worker 进入 Processing。

每次写入对象键与失败保全的唯一规则见[对象发布边界](./UploadRecordRevision.md#新对象键与发布边界)：保留 student/date/record 前缀，文件名为随机 `image_{Guid:N}.jpg`，不使用 index/count/Version；Copy 后保留 staging，直到 Save 正常返回才尽力删除。任何失败/未知 commit 不主动删除输入；Save 已尝试则保留候选。队列异常可能发生在已提交之后，沿用异常表达但不回滚/删除发布对象，调用方重读权威记录。

## 查询与删除

- `GetUploadRecordAsync(id, studentId)` 按学生过滤，未匹配返回 null。
- `GetUploadRecordsAsync(studentId, status, page, pageSize)` 按创建时间倒序；page<=0 用 1，pageSize<=0 用 10，最大 100，status>0 时过滤。
- `CheckImagesExistAsync(studentId, imageHashes)` 保持输入顺序并通过已有懒验证返回存在性；hash/历史记录 ID 不是权限证据。
- `DeleteUploadRecordAsync` 查询学生归属并拒绝 Processing；沿用现有删除记录及可选 OSS 清理。数据库外键将指纹 upload_record_id SET NULL，指纹保留用于后续懒验证/对账，不声称删除记录等于立即删除全部指纹。

图片追加/移除、退回与重置见[上传记录修订](./UploadRecordRevision.md)，旋转见[图片旋转](./ImageRotation.md)。当前状态枚举只有 Pending/Processing/Returned。Student 不拥有 Mistake 审核生命周期，不定义 UnderReview/Failed 锁。

## 验证、兼容与限制

现有 `src/Tests/Services/ImageUploadDomainServiceTests.cs` 与仓储测试覆盖创建、SHA-256 去重、按学生查询、分页、删除及 clientHashes 回退。`src/Tests/ImageObjectWritesPostgresTests.cs` 以专属随机 PostgreSQL 15 数据库验证四写入口独立对象键、失败原子性、Save 响应未知、staging 与 postcommit queue/cleanup 保全。命令及专属连接要求见[修订文档验证入口](./UploadRecordRevision.md#消费兼容与验证)。

路径作为大小写敏感的 opaque 对象键交给 Portal（含管理端）与 Mistake；旧键保持可读，不要求 DTO 解析文件名。无 schema/secret/路由迁移。新键提供局部防覆盖，不保证 snapshot/freeze、跨服务 Saga/幂等、全局引用 GC 或零孤儿；不得把保留旧图当作已证明可清理对象。回滚旧二进制重新引入覆盖风险，须关闭编辑/受控维护并保留已有对象与数据库引用。
