# ADR-0017：受管错题以持久 Saga 完成退回

> 该能力已随 Mistake 服务迁出（[ADR-0031](./0031-retire-mistake-to-emenda.md)）在平台侧退役：Standalone 模式无法启用受管来源族，存量受管数据转为只读遗留；文档随服务存续于 Emenda 仓库。下文为历史决定记录。

- 状态：已采纳
- 范围：Mistake Learning、Learner、对象存储

旧退回先移动图片并删 item，随后 Student 回调失败会丢失重试关联。不可变来源与可编辑 Returned Upload 的主责不同：前者持续保护，后者可合法修订、消费、删除。共享跨数据库事务与 OSS 事务不存在。

采用 PD-008 A 的持久 Saga：每实际 managed item 一个永久操作，先保存意图与每次独立图片 reservation，正常 Copy 完成且有效 source fence 持久 CopySettled 后才核验/发布，固定 payload 后只使用同 operation。Student 专用可信历史 receipt 证明原载荷提交；Mistake 在同短事务内保存 receipt、Completed、保留 item 的 Rejected 终态和一条最终日志。默认业务投影隐藏 tombstone，历史与不可变创建结果保留。

选择持久状态与恢复 worker，使每个部分失败有可复核产物并接受孤儿副本，不做删除补偿。没有 CopySettled 的旧任务不能因字节匹配被公开，以免晚到 Copy 覆盖 Student 可编辑键。相比无独立 outbox 的 best effort，进程恢复仍保持同 item/operation/payload；本范围无需建立另一消息投递主责。

唯一执行语义在 SourceReturns（文档已随服务迁出至外部仓库 Emenda，ADR-0031），提供方主责和原摘要在 [ReturnedReceipt](../../src/services/ruoyu.student/docs/Integration/Mistake/ReturnedReceipt.md)。来源维持 SourceRetained，source/target/operation/unknown candidate pins 保留；不引入 source release、GC 或 legacy 修复。默认关闭能力，非空状态禁止 Down/旧 binary 回退。共享 rollout 仍需固定消费者与完整引用合同。
