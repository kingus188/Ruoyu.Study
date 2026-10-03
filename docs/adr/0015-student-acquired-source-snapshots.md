# ADR-0015：Student 显式取得来源快照与后继交接边界

- 状态：Accepted
- 日期：2026-10-02

## 背景

ContentRevision 仅标识 Student 当前内容。分类会先进入 Processing 再发布分类内容；将全部 Processing 冻结会改变既有工作流。COW 保留旧对象也不能约束其它记录共享旧键后的迟到 Delete。当前 Mistake 仍直接移动源图，外部 StorageAudit 旧分页/大小写不敏感扫描不能证明引用全集。

## 决定

Student 提供单一条件 acquire/durable query 协议，只冻结显式成功取得的 Upload Record。原有路径与独立 rotations、学生归属和逐图服务器 hash/length 存持久不可变 manifest；保留真实原记录，RESTRICT 外键与 canonical 内容/DELETE 数据库 guards 覆盖当前 EF/旧 SQL writer。对象取得、当前来源引用检查、物理 Delete 和复用旧键的 Returned 发布共享 exact-key advisory 锁；Delete 锁保持到真实外部调用结束。无需额外 S3 快照 namespace。

只发布 Absent/Acquired 提供方终态；不自动接线旧 consumer，不提供无目标全量引用证明的 release/ack、TTL 或 GC。新路由始终 scoped 服务身份，默认关闭新取得；禁用后已有 GET/guards/pins 继续。wire 与唯一状态表仅维护于[来源快照](../../src/services/ruoyu.student/docs/Integration/Mistake/SourceSnapshot.md)。

## 取舍与结果

相较全部 Processing 冻结，显式取得保持普通分类/编辑兼容；领取先赢时分类第二次内容写被拒绝，不能虚报成功。相较先查 pin 后无锁 Delete，路径锁和全部当前 refs 关闭数据库提交后迟到删除的窗口。相较独立隐藏对象副本，本方案沿 COW 原键，避免第二对象生命周期，但不能拦截其它持有 S3 权限的旧 binary 或外部覆盖/删除。

因此正式启用要求先部署具备保护的 Student 版本，并停止旧 Mistake direct movers/manual CompleteReview 和 destructive audit，等待后继 durable handoff 消费。业务 claim、目标结果及全量引用/条件确认由 Mistake 与后继契约主责；提供方取得不代表跨服务完成。有任何快照时禁止 schema Down 与 guardless app/helper 回退；恢复保留数据、原对象和 guards。运维权威见[Student 部署](../../src/services/ruoyu.student/docs/development/Deployment.md#来源快照启用与回退)。

永久current FK/freeze边界由后继[ADR-0018](./0018-source-handoff-protected-archive.md)承接：绑定原消费receipt后归档保护，snapshot/原pins仍永久而current可继续处理。
