# ADR-0016：保留来源的原子业务入库

> 该能力已随 Mistake 服务迁出（[ADR-0031](./0031-retire-mistake-to-emenda.md)）在平台侧退役：Standalone 模式无法启用受管来源族，存量受管数据转为只读遗留；文档随服务存续于 Emenda 仓库。下文为历史决定记录。

- 状态：已采用
- 上下文：Learner → Mistake Learning

Student Acquired snapshot 只证明完整不可变来源与永久 pin，不分配题目。Mistake 以 source/revision 与合法区域集合拥有持久 Source Intake，首个合法 Automatic/Manual 模式互斥；共同服务同时物化真实 item、Created 日志和永久请求重放结果。数据库时钟 lease/fence 约束多实例提交，业务身份使用版本化完整 canonical，hash 只辅助索引。

选择保留来源而不在创建后立即 best-effort copy/delete/remove。分布式提交无法用一个本域事务证明目标复制、来源确认或退回成功；创建后删源会破坏已批准的数据保全选择。代价是来源长期保留，新条目不允许旧 reject/delete/CompleteReview；后继 durable forward/reverse Saga、全引用与条件确认须另行交付。

HTTP 两个创建入口与 polling 必须调用同一服务。默认 off，新领取要求 strict/resource + trusted identities 与 HTTPS RS256 provider；disable/restart 只能停止新领取，不能丢失 manifest/result/guard 或降回旧 mover。旧非managed兼容、既有重复整治和外部 Admin 新参数升级仍在父 Issue，不能推断为新模式的来源安全保证。

唯一行为模型见 SourceIntake（文档已随服务迁出至外部仓库 Emenda，ADR-0031）。非空 schema 不支持破坏性 Down/旧 binary 回退，允许保留新 binary/schema 的停领取或经过停写、验证的完整备份恢复。无 pin TTL、source release/ack 或 GC。

后继完整交接采用[ADR-0018](./0018-source-handoff-protected-archive.md)，原SourceRetained/永久pins与创建重放不变，条件消费只推进当前内容生命周期。
