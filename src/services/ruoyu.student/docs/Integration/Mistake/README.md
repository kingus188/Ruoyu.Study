# Mistake

> **注（[ADR-0031](../../../../../../docs/adr/0031-retire-mistake-to-emenda.md)）**：Mistake 服务已迁出为外部仓库 [Emenda](https://github.com/philfanzhou/Emenda)，这些端点的 Mistake 消费方现为 Emenda 产品（轮询采集继续，wire 合同与 ADR-0014 服务身份不变）；审核退回不再创建 Student 退回记录。以下历史文档保持原文。

本功能块描述 `ruoyu.student` 与 `ruoyu.mistake` 之间的交互点。

## 当前功能点

- [来源条件消费与历史交接回执](./SourceHandoff.md)
- [显式来源快照](./SourceSnapshot.md)

- [历史退回回执](./ReturnedReceipt.md) — 始终服务认证的原载荷确认，当前记录编辑或删除不改变原回执。

- `GET /api/uploads/processing/scan` — Mistake 使用的 Processing 游标扫描。首次请求不带 `cursor`，`pageSize` 默认为 50，允许 1–100；响应 `{success:true,data:{items,hasMore,nextCursor}}`。`hasMore=true` 时必须携带 `nextCursor` 请求下一页，成功空页表示本轮结束。游标为版本 1、不透明且有效 24 小时；非法、过期或超限输入返回 400。Student 不在错误响应中返回连接信息或数据行。
- `GET /api/uploads/processing?page=...` — 保留原有 offset 分页供未迁移调用方使用；Mistake worker 不再使用它。
- `POST /api/uploads/{recordId}/remove-processed`（RemoveProcessedImages）— mistake 处理完图片后移除已处理路径。三态语义（IKJEY6）：记录存在 → 现有移除逻辑（对已移除路径幂等无副作用；全部移除时删除记录并写入删除墓碑 `upload_record_removal_tombstone`，见 [database/tables/upload_record_removal_tombstone.md](../../database/tables/upload_record_removal_tombstone.md)）；记录不存在且墓碑存在 → `Success=true, RecordDeleted=true, RemainingImageCount=0`（重放成功，响应丢失/调用方重启后安全重试）；记录不存在且无墓碑 → `Success=false` 且 `errorKind="unknown_record"`（未知记录，需上游核查，不可静默重试）。响应 DTO 新增 `errorKind`（"none"/"unknown_record"），既有字段不变（兼容扩展）。存量已删除记录无墓碑，重放按 unknown_record 返回，历史缺口由对账处理，不回填。
- `POST /api/students/{studentId}/uploads/returned`（CreateReturnedUploadRecord）— mistake 审核退回后创建退回记录。请求可选携带 `operationId`（幂等键，非空、≤128 字符，仅允许字母、数字、`.`、`_`、`:`、`-`，非法输入 400）：服务端按 `studentId + imageEntries(path,type 顺序敏感) + comments + returnReason` 计算规范化 payload digest 并连同 `operationId` 持久化到 `returned_record_operation`（见 [database/tables/returned_record_operation.md](../../database/tables/returned_record_operation.md)）。四态语义：同 `operationId` + 同 digest 重放返回既有记录且响应 `replayed=true`，不新建 record 或 fingerprint；同 `operationId` + 异 digest 返回 409 且无副作用；省略 `operationId` 时行为与历史版本完全一致（不写操作表）；任一图片对象下载或哈希计算失败时整个创建失败（`success=false`），`image_upload_record`、`image_fingerprint`、`returned_record_operation` 三表零写入——指纹哈希只落按对象字节计算的真实 SHA-256，不再以随机 Guid 充当（调用方按结果未知归类，可经回查端点确认 404 后用同一 `operationId` 重试）；历史遗留的 Guid 形态指纹行由 Student 的 `FingerprintCleanupWorker` 周期对账清扫（可读对象重算真实哈希回填，同 `(真实哈希, student)` 已有行或对象不可读则删除该行），无需调用方处理。`operationId` 是幂等键不是授权凭据，端点认证开关与 scope 见 [服务身份](./ServiceIdentity.md)。
- `GET /api/uploads/returned/{operationId}` — 退回操作终态回查（只读）：存在时返回 `{operationId, studentId, uploadRecordId, createdAt, record}`（record 为概要，记录已被后续业务删除时为 null）；不存在返回 404。供调用方在写回调响应丢失后确认结果再决定是否重试。

## 边界说明

- **依赖方向**：仅 `mistake -> student`（单向，无循环依赖）
- `mistake -> student`（轮询采集）：Mistake 服务定时轮询 Student 的 Processing 状态上传记录，获取标记为 "mistake" 的图片
- `mistake -> student`（处理完成）：Mistake 处理完图片后通知 Student 移除已处理路径，Student 自动删除空记录
- `mistake -> student`（退回）：Mistake 审核退回时创建新的 Returned 上传记录，与原始记录无关
- **不再有 student -> mistake 调用**：Student 服务不再调用 Mistake 服务，VL 分析已移至 Mistake

## 扫描边界与部署

首请求的界限来自 Student 数据库时钟。Student 以 `(created_at,id)` 降序稳定排序，在后续页只读取严格小于上一位置、且 `processing_entered_at` 不晚于首轮界限的 Processing 行。数据库触发器在进入 Processing 时记录数据库时间，不能从创建时间推断入态；晚于界限的记录由下一轮发现。扫描期间删除、离开 Processing 或更新的行可以不再出现在本轮，下一轮重新扫描；此协议不提供长事务快照或恰好一次处理。Student 仍拥有状态和图片内容，Mistake 只保存外部引用。

先发布含 `AddProcessingScanFence` 迁移的 Student，再启用本版 Mistake worker。两服务同仓提交不代表部署顺序有保证；如果先发布 Mistake，新读取端点返回 404，worker 会记录故障并停止本轮，直到 Student 就绪，绝不退回有漏页风险的旧 offset 读取。回退 Mistake 可继续使用 Student 的旧端点；保留新增列和触发器，回退 Student 数据库前需停写、备份并确认没有新 Mistake 消费方。

## 服务身份

专用服务 JWT、strict 兼容开关与 accounts 路由见 [ServiceIdentity.md](./ServiceIdentity.md)。幂等 operationId 只负责重放语义，不授予服务身份。

## 来源对象键与编辑兼容

Student 四条来源写入口为每次写入分配新 GUID 对象键；路径、JSON、Type 和排序合同保持兼容，旧路径仍可读。消费方按大小写敏感 opaque 键传递引用，编辑后重读权威记录，不用 index/count/Version 推导内容身份。旋转保留旧对象，不代表来源 snapshot/freeze 已完成，也不授权任何人仅凭当前 record 换路径清理旧对象（存储审计已随 ADR-0030 退役）。失败/未知 commit 先查权威记录，不自行删除候选/旧图，提交后队列失败也不等于未提交。细节见[对象发布边界](../../modules/ImageUpload/UploadRecordRevision.md)。

## 当前来源内容身份

所有 Student UploadRecord 响应（包括 processing scan、旧分页、returned 创建/重放与操作回查的非空 Record）新增 `contentRevision` UUID 字符串。该值来自与 row 同一事务发布的数据库字段。图片路径、类型、顺序、旋转或 StudentId 变化换身份；普通元数据变化保持身份。`Version` 是乐观并发栅栏，游标/fence 只限制扫描范围，三者不能互换。旧 mirrored consumer 可忽略新字段；当前 Mistake worker 没有因此得到冻结/历史快照/条件删除协议，仍须后继协议提供权威条件保证。详见[来源修订](../../modules/ImageUpload/UploadRecordRevision.md)。

## 显式来源快照

提供方条件 PUT/持久 GET、始终授权的 uploads.snapshot、record freeze 与源对象保护见[SourceSnapshot.md](./SourceSnapshot.md)。只有显式 Acquired 生效；旧 remove/edit 对该来源返回 HTTP409 source_frozen，普通元数据/reset 不解冻。Mistake通过SourceIntake接入，新领取默认关闭；完成[条件交接](./SourceHandoff.md)后原snapshot归档保护，当前允许后续内容处理。
