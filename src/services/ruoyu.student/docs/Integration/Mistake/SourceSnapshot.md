# 不可变来源快照

Student 提供显式、条件领取的来源快照。成功领取保留当前 Upload Record 的真实内容与原对象键；普通 Processing 记录不会自动冻结。Processing 是分类过渡及轮询状态，不证明分类第二次内容写已完成。[ADR-0015](../../../../../../docs/adr/0015-student-acquired-source-snapshots.md) 定义提供方与后继交接边界。

## 输入、授权与响应

同一路径提供两个方法：

```text
PUT /api/integrations/mistake/uploads/{recordId:guid}/snapshots/{expectedRevision:guid}
GET /api/integrations/mistake/uploads/{recordId:guid}/snapshots/{expectedRevision:guid}
```

两个 UUID 必须非零，只是来源与当前 ContentRevision 条件，不授予访问权限。请求没有可指定的 path、hash、StudentId、snapshotId 或 TTL。两个方法始终要求本地 `MistakeService` scheme、可信 RS256 服务主体和独立 `uploads.snapshot` scope，不采用 `RequireAuthentication=false` 的匿名兼容窗口或用户 admin 角色。匿名、非法签名/issuer/audience/subject/寿命返回 401；合法服务缺 scope 返回 403，均在数据库/OSS 调用前拒绝。密钥 ring、60 秒寿命与轮换沿[服务身份](./ServiceIdentity.md)。

成功直接返回独立 JSON manifest，旧 UploadRecord DTO 不改形：

| 字段 | 语义 |
|---|---|
| `snapshotId` | 服务端生成、持久 UUID |
| `sourceUploadId` / `studentId` / `contentRevision` | 被领取的当前来源身份、学生归属与内容条件 |
| `acquiredAt` / `acquiredBy` | 数据库时钟与经认证的固定服务 subject |
| `images` | 原有全部有序 Path/Type，每项 `path,type,length,sha256`；length 与小写 SHA-256 来自服务器完整读取的真实字节 |
| `imageRotations` | 原独立有序旋转列表；不补零、不按图片数裁齐 |

顺序、重复路径、大小写和 Unicode 原样保留；相同原键只读取一次，manifest 仍保留每个位置。包括非 mistake 条目在内的所有图片都必须可读，不返回部分成功。长度不相信客户端或 Stream.Length，流读取至 EOF。

失败返回 `{success:false,errorKind}`；冻结的旧修改/删除入口返回 HTTP 409 与 `{success:false,errorKind:"source_frozen",message:...}`。

| 条件 | HTTP / errorKind |
|---|---|
| 首次成功 PUT | 201 + manifest |
| 同 source/revision 重放 PUT，或已有 GET | 200 + 完全相同 manifest，不重新读取或分配身份 |
| 非零条件非法 | 400 / `invalid_condition`；不匹配 GUID 路由由路由层 404 |
| 来源不存在 / 快照尚未取得 | 404 / `source_not_found` / `snapshot_not_found` |
| revision 不匹配 | 409 / `revision_conflict` |
| 新领取时不处于 Processing | 409 / `source_state_conflict` |
| 无图片或没有精确 `type=mistake` 条目 | 409 / `source_content_conflict` |
| 正式源对象 missing/访问不可读 | 422 / `source_unavailable` |
| 不支持的对象键 | 422 / `unsupported_source` |
| 新领取开关关闭 | 503 / `acquisition_disabled`；已有 GET 仍可用 |
| 数据库、传输故障、内部期限或未知提交结果 | 503 / `source_dependency_unavailable` |
| 调用方取消 | 传播取消，不包装为成功 |

可捕获键仅为既有正式 `uploads/` 或 `mistakes/` 键，不解析旧文件名。排除 `uploads/staging/`、`uploads/homework/`、`uploads/thumbnails/`、共享 ThumbnailHelper 识别的 `_thumbnail/_small/_medium.jpg` 可变缩略图、其它 namespace、空路径段、`.`/`..`、反斜线、控制字符/NUL 与不完整 surrogate。合法 supplementary Unicode 保持原样；不可读键失败，不静默归一化或丢图。

## 唯一持久语义模型

取得协议只有 `Absent` / `Acquired`，manifest永久不变。[SourceHandoff](./SourceHandoff.md)另以原消费receipt区分active freeze与archived-protected；没有自动过期、物理释放或GC状态。

| 事件 × 产物 | 结果 |
|---|---|
| 首次满足条件且全部原图读取成功 | 同一事务写唯一快照，提交确认后 201；原记录/字节保留 |
| 两实例同条件、响应丢失后重试/GET | 同一 snapshotId 和完整 manifest，200；既有重放不依赖当前 status |
| 编辑/分类内容先提交 | 领取等待后读取当前 revision，拒绝旧条件，无快照 |
| 领取先提交 | 未消费时后续 StudentId、Path/Type/顺序/rotation 修改或 DELETE 被数据库拒绝；元数据/status/等价旧序列化允许 |
| 取消或提交前失败 | 事务回滚，原图保留，fresh context 销毁，无 tracker 外泄 |
| COMMIT 响应未知或提交后 HTTP 丢失 | 不推断回滚、不补偿删除；同条件 GET/PUT 确认 Absent 或同一 Acquired |
| 其它记录共享原键并先删除数据库关联 | 迟到物理删除重新取得 exact-key 锁，检查全部当前 logical refs 与快照引用，有引用则保留并记录 deferred cleanup |
| 进程重启、状态 reset、禁用新领取 | Acquired、manifest、内容/删除 guards 和对象保护仍有效 |

## 事务、内容与对象保护

仓储以 fresh context、READ COMMITTED 显式事务 `SELECT ... FOR UPDATE` 锁来源行，优先读已有快照，再检查当前 revision/state/content。对所有不同原键按 Ordinal 稳定排序取得事务 advisory locks，读取完整字节并算 hash/length，保持行锁和路径锁直到快照提交。获取锁最多等待 5 秒，capture 操作有 30 秒期限；取消/数据库故障失败关闭。

数据库唯一 `(source_upload_id,content_revision)`及immutable UPDATE/DELETE/TRUNCATE守卫保证持久重放；snapshot不再FK当前record，receipt→snapshot仍RESTRICT，旧记录被合法消费/删除后历史仍可重放。来源 freeze 守卫复用[数据库内容修订](../../modules/ImageUpload/UploadRecordRevision.md)的 canonical logical 投影，不另外定义 JSON/Unicode reader。旧 EF/SQL 写方也不能通过 status reset、伪造 ContentRevision 或改变序列化空白绕过；普通元数据保持可更新。

Student 的全部正式源对象清理，包括 SafeDelete 的 staging caller、user/admin 删除/移除、RemoveProcessedImages 和 FingerprintCleanupWorker，共用 SourceObjectProtection。它用独立事务取得同一 exact-key advisory lock，检查全部当前来源的 canonical 路径与快照 object_keys和[消费receipt](./SourceHandoff.md)的target_keys；不走受学生/行数分页限制的 GetAllUploads，也不以指纹代替引用。比较保持区分大小写。S3 Delete 会连带清理推导缩略图，因此一次删除也锁住并检查这些实际受影响键；任一键有引用即延后整个物理清理。

锁覆盖外部 Delete 全过程；IOssService 没有取消参数，Delete 一旦开始须等待真实调用结束再释放锁，不能因本地 WaitAsync 超时让后续发布与仍在执行的 Delete 重叠。检查失败、锁超时、取消或 Delete 拒绝/异常只保留对象。日志仅包含固定原因和路径派生短 ObjectId；快照路由不记录图片字节、完整 hash、JWT 或签名 URL。

Student no longer creates returned records from existing paths. Historical return receipts remain readable. Rotation uses the existing [copy-on-write failure rules](../../modules/ImageUpload/UploadRecordRevision.md): an unknown commit outcome does not authorize deleting the candidate or source.

应用对显式来源提前报告 source_frozen，数据库是 capture 竞争最终栅栏。指纹、record 和 removal tombstone 在同一 Save 中回滚；失败清 tracker。cleanup 查询排除尚未消费的active snapshot，遇到刚取得竞态跳过这条并继续；整批冻结不会无限重取。分类第二次 Save 遇 freeze 明确停止，不声称已改分类；启动 reset 只是元数据，不释放快照。

## 能力开关与消费者边界

`Student:Integration:Mistake:SourceSnapshots:Enabled` 是启动快照，默认 false。非法 bool 或 true 无有效公钥 ring 启动失败；false 只拒绝 PUT，GET、数据库 guards 和对象保护一直有效。历史记录不回填快照，不把全部 Processing 冻结。

Mistake 的来源入库（SourceIntake，文档随服务迁入外部仓库 Emenda，ADR-0031）显式消费此协议并保持 SourceRetained、零 copy/delete/remove；关闭新模式的未受管旧 Worker 与 legacy CompleteReview 仍可能直接移走/删除源对象。此提供方不控制拥有 S3 权限的其它进程；上线 capture 前必须完成[部署门禁](../../development/Deployment.md#来源快照启用与回退)，停止旧 direct movers/manual CompleteReview 和破坏性外部 StorageAudit。提供方 snapshot 不是业务 claim、多区域结果、目标复制或完成确认。

[SourceHandoff](./SourceHandoff.md)绑定同snapshot原内容、完整固定目标字节与原历史receipt，在原子消费后解除当前内容freeze但永久保留旧pins。当前没有物理release、TTL或隐藏S3 snapshot namespace。StorageAudit 现有分页/不区分大小写扫描不能证明引用全集，不授权 GC。

## 验证

`SourceSnapshotPostgresTests` 使用独立 PostgreSQL15 随机库、实际文件 OSS 字节替身与 fresh HTTPS Kestrel/正常 CA+SAN 验证/真实 RS256 服务凭据，覆盖上述条件、并发、取消/未知提交、全部 Student 删除链、worker、迁移/guard 修复、受控 Down 与真实 pg_dump 恢复。它不是 live S3 部署验证。`MistakeServiceAuthenticationHttpTests` 覆盖新旧路由拒绝矩阵与业务零调用；既有 ContentRevision/ImageObjectWrites 测试继续约束 canonical/COW。

```bash
cd src/services/ruoyu.student/src
dotnet build Ruoyu.Study.Student.sln --configuration Release
dotnet test Ruoyu.Study.Student.sln --configuration Release
```

提供 `STUDENT_SCAN_TEST_CONNECTION` 为可创建/删除随机库的自有 PG15 admin 连接；backup case 另需 `STUDENT_SNAPSHOT_TEST_PG_CONTAINER` 指向同一自有 PG 容器。不得指向共享业务库。仓库验证与三前端构建沿 pre-commit 实际命令；没有新前端产品流程。

Mistake 的来源目标物化（SourceTargets，文档随服务迁入外部仓库 Emenda，ADR-0031）只复制其已提交组实际引用的原图；独立候选与选定目标由消费方主责。它不改变本提供方的snapshot/pin保护，不调用remove/ack/release，也不证明来源可释放或完整handoff。
