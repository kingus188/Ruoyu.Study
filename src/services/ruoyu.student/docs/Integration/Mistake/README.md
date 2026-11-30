# Student integration with Emenda

Student exposes historical upload queries and cleanup operations under the [ADR-0014 service identity](./ServiceIdentity.md). Emenda owns new worksheet uploads and mistake review. See [ADR-0031](../../../../../../docs/adr/0031-retire-mistake-to-emenda.md).

## Polling and removal

- `GET /api/uploads/processing/scan` — Cursor scan for Emenda Processing uploads.首次请求不带 `cursor`，`pageSize` 默认为 50，允许 1–100；响应 `{success:true,data:{items,hasMore,nextCursor}}`。`hasMore=true` 时必须携带 `nextCursor` 请求下一页，成功空页表示本轮结束。游标为版本 1、不透明且有效 24 小时；非法、过期或超限输入返回 400。Student 不在错误响应中返回连接信息或数据行。
- `GET /api/uploads/processing?page=...` — Compatibility endpoint for offset pagination.
- `POST /api/uploads/{recordId}/remove-processed`（RemoveProcessedImages）— mistake 处理完图片后移除已处理路径。三态语义（IKJEY6）：记录存在 → 现有移除逻辑（对已移除路径幂等无副作用；全部移除时删除记录并写入删除墓碑 `upload_record_removal_tombstone`，见 [database/tables/upload_record_removal_tombstone.md](../../database/tables/upload_record_removal_tombstone.md)）；记录不存在且墓碑存在 → `Success=true, RecordDeleted=true, RemainingImageCount=0`（重放成功，响应丢失/调用方重启后安全重试）；记录不存在且无墓碑 → `Success=false` 且 `errorKind="unknown_record"`（未知记录，需上游核查，不可静默重试）。响应 DTO 新增 `errorKind`（"none"/"unknown_record"），既有字段不变（兼容扩展）。存量已删除记录无墓碑，重放按 unknown_record 返回，历史缺口由对账处理，不回填。
## Historical source and return contracts

Student retains its [source snapshots](./SourceSnapshot.md), [handoff receipts](./SourceHandoff.md) and [return receipts](./ReturnedReceipt.md). These contracts cover retained data and the previous managed-source integration.

## 扫描边界与部署

首请求的界限来自 Student 数据库时钟。Student 以 `(created_at,id)` 降序稳定排序，在后续页只读取严格小于上一位置、且 `processing_entered_at` 不晚于首轮界限的 Processing 行。数据库触发器在进入 Processing 时记录数据库时间，不能从创建时间推断入态；晚于界限的记录由下一轮发现。扫描期间删除、离开 Processing 或更新的行可以不再出现在本轮，下一轮重新扫描；此协议不提供长事务快照或恰好一次处理。Student 仍拥有状态和图片内容，Mistake 只保存外部引用。

The cursor scan requires the database fence from the `AddProcessingScanFence` migration.

## 服务身份

专用服务 JWT、strict 兼容开关与 accounts 路由见 [ServiceIdentity.md](./ServiceIdentity.md)。幂等 operationId 只负责重放语义，不授予服务身份。

## 来源对象键与编辑兼容

Rotating a historical image publishes a new GUID object key and retains the original object. Consumers pass keys as opaque, case-sensitive values and re-read the record after an edit or an uncertain commit. A changed path alone does not authorize deletion. See [source object publication](../../modules/ImageUpload/UploadRecordRevision.md).

## 当前来源内容身份

Student upload queries return the row’s `contentRevision` UUID, including scans, pagination and a non-null record resolved by return operation ID. Changes to image paths, types, order, rotations or student ID publish a new revision in the same transaction. Metadata edits preserve it. `Version` controls optimistic concurrency and the cursor fence bounds scans. See [source revisions](../../modules/ImageUpload/UploadRecordRevision.md).
