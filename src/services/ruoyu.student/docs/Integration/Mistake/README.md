# Student integration with Emenda

Emenda polls Student using the [ADR-0014 service identity](./ServiceIdentity.md) and reports processed images after copying them. It owns mistake review and persists rejection without writing a new Student Returned record. See [ADR-0031](../../../../../../docs/adr/0031-retire-mistake-to-emenda.md).

## Polling and removal

- `GET /api/uploads/processing/scan` — Cursor scan for Emenda Processing uploads.首次请求不带 `cursor`，`pageSize` 默认为 50，允许 1–100；响应 `{success:true,data:{items,hasMore,nextCursor}}`。`hasMore=true` 时必须携带 `nextCursor` 请求下一页，成功空页表示本轮结束。游标为版本 1、不透明且有效 24 小时；非法、过期或超限输入返回 400。Student 不在错误响应中返回连接信息或数据行。
- `GET /api/uploads/processing?page=...` — Compatibility endpoint for offset pagination.
- `POST /api/uploads/{recordId}/remove-processed`（RemoveProcessedImages）— mistake 处理完图片后移除已处理路径。三态语义（IKJEY6）：记录存在 → 现有移除逻辑（对已移除路径幂等无副作用；全部移除时删除记录并写入删除墓碑 `upload_record_removal_tombstone`，见 [database/tables/upload_record_removal_tombstone.md](../../database/tables/upload_record_removal_tombstone.md)）；记录不存在且墓碑存在 → `Success=true, RecordDeleted=true, RemainingImageCount=0`（重放成功，响应丢失/调用方重启后安全重试）；记录不存在且无墓碑 → `Success=false` 且 `errorKind="unknown_record"`（未知记录，需上游核查，不可静默重试）。响应 DTO 新增 `errorKind`（"none"/"unknown_record"），既有字段不变（兼容扩展）。存量已删除记录无墓碑，重放按 unknown_record 返回，历史缺口由对账处理，不回填。
## Historical source and return contracts

Student retains its [source snapshots](./SourceSnapshot.md), [handoff receipts](./SourceHandoff.md) and [return receipts](./ReturnedReceipt.md). These contracts cover retained data and the previous managed-source integration. The current Emenda Standalone worker uses polling and removal.

## 扫描边界与部署

首请求的界限来自 Student 数据库时钟。Student 以 `(created_at,id)` 降序稳定排序，在后续页只读取严格小于上一位置、且 `processing_entered_at` 不晚于首轮界限的 Processing 行。数据库触发器在进入 Processing 时记录数据库时间，不能从创建时间推断入态；晚于界限的记录由下一轮发现。扫描期间删除、离开 Processing 或更新的行可以不再出现在本轮，下一轮重新扫描；此协议不提供长事务快照或恰好一次处理。Student 仍拥有状态和图片内容，Mistake 只保存外部引用。

Deploy Student with the `AddProcessingScanFence` migration before starting the Emenda worker. The cursor scan requires the database fence.

## 服务身份

专用服务 JWT、strict 兼容开关与 accounts 路由见 [ServiceIdentity.md](./ServiceIdentity.md)。幂等 operationId 只负责重放语义，不授予服务身份。

## 来源对象键与编辑兼容

Student 四条来源写入口为每次写入分配新 GUID 对象键；路径、JSON、Type 和排序合同保持兼容，旧路径仍可读。消费方按大小写敏感 opaque 键传递引用，编辑后重读权威记录，不用 index/count/Version 推导内容身份。旋转保留旧对象，不代表来源 snapshot/freeze 已完成，也不授权任何人仅凭当前 record 换路径清理旧对象（存储审计已随 ADR-0030 退役）。失败/未知 commit 先查权威记录，不自行删除候选/旧图，提交后队列失败也不等于未提交。细节见[对象发布边界](../../modules/ImageUpload/UploadRecordRevision.md)。

## 当前来源内容身份

所有 Student UploadRecord 响应（包括 processing scan、旧分页、returned 创建/重放与操作回查的非空 Record）新增 `contentRevision` UUID 字符串。该值来自与 row 同一事务发布的数据库字段。图片路径、类型、顺序、旋转或 StudentId 变化换身份；普通元数据变化保持身份。`Version` 是乐观并发栅栏，游标/fence 只限制扫描范围，三者不能互换。旧 mirrored consumer 可忽略新字段；当前 Mistake worker 没有因此得到冻结/历史快照/条件删除协议，仍须后继协议提供权威条件保证。详见[来源修订](../../modules/ImageUpload/UploadRecordRevision.md)。
