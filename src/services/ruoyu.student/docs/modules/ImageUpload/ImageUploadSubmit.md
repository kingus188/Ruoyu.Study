# 图片上传提交

`UploadImagesAsync(record, images)` 从字节数组创建学生上传记录；`UploadImagesFromStagingAsync(record, stagingPaths, clientHashes)` 从已有暂存对象创建记录。接口、HTTP/JSON 与图片顺序保持既有兼容，Student 拥有上传记录和去重指纹，Portal 负责已授权学生上下文与文件接入。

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

路径作为大小写敏感的 opaque 对象键交给 Portal、Mistake 与外部 Ruoyu.Admin；旧键保持可读，不要求 DTO 或 storage audit 解析文件名。无 schema/secret/路由迁移。新键提供局部防覆盖，不保证 snapshot/freeze、跨服务 Saga/幂等、全局引用 GC 或零孤儿；不得把保留旧图当作已证明可清理对象。回滚旧二进制重新引入覆盖风险，须关闭编辑/受控维护并保留已有对象与数据库引用。
