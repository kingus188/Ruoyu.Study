# Mistake

本功能块描述 `ruoyu.student` 与 `ruoyu.mistake` 之间的交互点。

## 当前功能点

- `GET /api/uploads/processing/scan` — Mistake 使用的 Processing 游标扫描。首次请求不带 `cursor`，`pageSize` 默认为 50，允许 1–100；响应 `{success:true,data:{items,hasMore,nextCursor}}`。`hasMore=true` 时必须携带 `nextCursor` 请求下一页，成功空页表示本轮结束。游标为版本 1、不透明且有效 24 小时；非法、过期或超限输入返回 400。Student 不在错误响应中返回连接信息或数据行。
- `GET /api/uploads/processing?page=...` — 保留原有 offset 分页供未迁移调用方使用；Mistake worker 不再使用它。
- `RemoveProcessedImages` — mistake 处理完图片后移除已处理路径
- `CreateReturnedUploadRecord` — mistake 审核退回后创建退回记录

## 边界说明

- **依赖方向**：仅 `mistake -> student`（单向，无循环依赖）
- `mistake -> student`（轮询采集）：Mistake 服务定时轮询 Student 的 Processing 状态上传记录，获取标记为 "mistake" 的图片
- `mistake -> student`（处理完成）：Mistake 处理完图片后通知 Student 移除已处理路径，Student 自动删除空记录
- `mistake -> student`（退回）：Mistake 审核退回时创建新的 Returned 上传记录，与原始记录无关
- **不再有 student -> mistake 调用**：Student 服务不再调用 Mistake 服务，VL 分析已移至 Mistake

## 扫描边界与部署

首请求的界限来自 Student 数据库时钟。Student 以 `(created_at,id)` 降序稳定排序，在后续页只读取严格小于上一位置、且 `processing_entered_at` 不晚于首轮界限的 Processing 行。数据库触发器在进入 Processing 时记录数据库时间，不能从创建时间推断入态；晚于界限的记录由下一轮发现。扫描期间删除、离开 Processing 或更新的行可以不再出现在本轮，下一轮重新扫描；此协议不提供长事务快照或恰好一次处理。Student 仍拥有状态和图片内容，Mistake 只保存外部引用。

先发布含 `AddProcessingScanFence` 迁移的 Student，再启用本版 Mistake worker。两服务同仓提交不代表部署顺序有保证；如果先发布 Mistake，新读取端点返回 404，worker 会记录故障并停止本轮，直到 Student 就绪，绝不退回有漏页风险的旧 offset 读取。回退 Mistake 可继续使用 Student 的旧端点；保留新增列和触发器，回退 Student 数据库前需停写、备份并确认没有新 Mistake 消费方。
