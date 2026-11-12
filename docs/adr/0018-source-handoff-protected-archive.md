# ADR-0018：来源条件消费与永久受保护归档

> 该能力已随 Mistake 服务迁出（[ADR-0031](./0031-retire-mistake-to-emenda.md)）在平台侧退役：Standalone 模式无法启用受管来源族，存量受管数据转为只读遗留；文档随服务存续于 Emenda 仓库。下文为历史决定记录。

- 状态：Accepted
- 日期：2026-10-03
- 上下文：Learner → Mistake Learning

## 背景与决定

已取得快照永久保留当前记录的外键会阻塞后续学习图片处理；仅移除来源或依靠目标ready又无法证明完整分组与跨库消费。本决定采用完整封口的固定持久Saga和提供方原消费回执，延续SourceRetained及数据保全边界。

Mistake以同source lease/fence封口全部实际终结组与Verified目标，固定完整canonical与唯一operation。Student独立检查原snapshot/current身份和全部真实目标字节，同事务保存原receipt与仅Type==mistake的精准消费。Mistake只由可信历史GET及本域最终commit确认Completed。Manual必须可信Admin显式封口；automatic以完整materialized计划为边界。

snapshot移除到当前record的RESTRICT外键，receipt→snapshot仍RESTRICT且不可变。未消费snapshot继续freeze当前内容；已消费旧snapshot成为永久Archived Protected Snapshot，原图与固定目标继续pin、历史owner不变，当前可合法新revision/删除。退休ID不能复活。新revision必须全部旧managed handoff.Completed且同历史student。

## 取舍与边界

相较永久冻结当前record，历史与current生命周期分开，混合homework/custom位置可继续处理。相较路径级移除或best-effortPUT确认，原子位置投影和原历史GET避免重复消费新版本及未知commit补偿删除。代价是全部原键/候选/历史永久存储、非空schema不可破坏性回退，需要完整备份恢复。

本决定承接[ADR-0015](./0015-student-acquired-source-snapshots.md)的永久current FK/freeze边界与[ADR-0016](./0016-mistake-retained-source-intake.md)的后继交接；不是SourceReleased、TTL、物理GC或外部全消费者rollout。普通SQL/旧EF受最终guards约束，数据库不证明S3bytes或认证DB账号，另持DB/OSS管理权限者不在保证内。

唯一执行模型在 SourceHandoffs（文档已随服务迁出至外部仓库 Emenda，ADR-0031），提供方合同在 [SourceHandoff](../../src/services/ruoyu.student/docs/Integration/Mistake/SourceHandoff.md)。
