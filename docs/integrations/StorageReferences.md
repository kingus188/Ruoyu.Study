# StorageReferences

> **Retired consumer**: Ruoyu.Admin, the only consumer, was stopped by [ADR-0030](../adr/0030-portal-hosted-administration.md) step 3. The endpoints stay off by default (`StorageReferences:Enabled=false`) until step 4 removes them with this contract.

`storage-references-v1` 提供 Student、Mistake、Homework 各自捕获时刻的完整引用集。Ruoyu.Admin 收齐并验证三个不可变快照后才列举对象，结果为“未观察到引用”的只读观察。`deletionAuthorized=false` 是协议常量，任何开关、请求、旧审计状态或快照都不能授予物理删除。三次数据库捕获不是跨数据库原子快照，也不能证明捕获后没有新增引用。

## HTTP 合同

[机器字段合同](./storage-references-v1.schema.json)与[语义校验器](./validate-storage-references-v1.py)对应以下唯一版本；提供方不能接收候选对象路径。

| 方法与精确路径 | 返回 |
|---|---|
| POST `/api/integrations/storage-audit/references/snapshots`，无 query/body | 201 metadata，包含 version/provider/snapshotId/createdAt/expiresAt/coverage/entryCount/pageSize/pageCount/sha256/deletionAuthorized |
| GET `/api/integrations/storage-audit/references/snapshots/{snapshotId:D}/pages/{index}`，无 query | 200 page，包含 version/provider/snapshotId/index/keys/isLast |

UUID 必须为小写非零 D 格式；index 是 canonical 非负十进制（不接受 `00`、负数、符号）。pageSize 固定500；pageCount=max(1,ceil(entryCount/500))。空集只有一页，keys=[]、isLast=true；恰500条也是一终页，不查询下一空页判断结束。最后一页之外每页恰500条，所有页的身份必须与 metadata 相同。

| 条件 | HTTP / 固定 errorKind |
|---|---|
| 未认证 / JWT 信任不符 | 401 / authentication_required |
| 合法凭据缺 scope / snapshot owner 不符 | 403 / scope_required 或 snapshot_owner_mismatch |
| 非精确输入 / 页越界 | 400 / invalid_request 或 invalid_page |
| 未找到 / 到期 | 404 / snapshot_not_found；410 / snapshot_expired |
| 开关关闭 | 503 / references_disabled |
| 读取/解析/持久数据损坏/限额/DB失败 | 503 / references_unavailable |

调用方取消传播取消，不生成可用半快照。失败响应不带原路径、JWT、凭据或数据库错误明细；不得把失败转为200空集。

## 引用全集与主责

每个 capture 用新 Npgsql connection，在一次 PostgreSQL REPEATABLE READ 事务中读取全部组件、验证、去重排序和插入不可变快照行后提交。快照的 createdAt 使用数据库 UTC 时钟，expiresAt 恰为其后10分钟。普通 writer 的后续提交不改变已有快照页；HTTP 取页不会跨请求保留事务。

| provider / 固定 coverage | 持久引用全集 |
|---|---|
| student / `current,fingerprint,acquired,archived,handoff-receipt` | 所有状态的 image_upload_record 经既有 upload_revision_paths canonical 内容规则读取；所有 image_fingerprint.oss_path（包括 FK SET NULL）；全部 active/archive upload_source_snapshot.object_keys；全部 source_handoff_receipt.target_keys |
| mistake / `item,practice,intake,target-object,target-attempt,return,return-object,return-attempt,handoff` | 所有 mistake_item.source_regions（含 Rejected 墓碑）、practice.image_paths；完整 source_intake.manifest 含 nonmistake；source_target_object.source_path 与全部 source_target_attempt.target_key（选定键由该关联保存）；source_return.original_item.sourceRegions 与固定 payload.imageEntries；所有 return_object source/target、return_attempt.object_key；独立 legacy_return 原图/固定 payload、legacy_return_object.source_path 与全部 legacy_return_attempt.object_key（含未选、Unknown、Completed）；全部 source_handoff.targets 的固定 source/target map |
| homework / `detail,daily-submission,annotation` | 所有 homework_detail.image_paths、homework_daily_submission.image_paths、homework_annotation.source_image_path |

无图键的 tombstone/returned_record_operation 不另造图引用；不解析日志、题目说明、Homework annotation marks 或用户自由文本猜测路径。null/空键、结构损坏、不能确定完整性的表示失败关闭；业务合法空数组无条目。Student 保留 string-array/object-array/raw-string 的既有 canonical 语义，不重新猜测格式。

键精确区分大小写和 Unicode，不 trim/lower/解码/normalization。去重按完整字符串 Ordinal，排序按 UTF-8 bytewise lexicographic（不是 UTF-16 Ordinal）。最多100000唯一键，完整 canonical 最多32MiB。canonical 是下列各字符串依次 UTF-8 编码，并逐个加4字节 little-endian Int32 字节长度前缀：`storage-references-v1,provider,entryCount invariant decimal,keys...`。sha256 为完整 canonical 的 SHA256 小写 hex。传输 JSON 的转义长度不替代 canonical 字节限额。 运维内存预算须包含数据库读取、JSON 解析、排序和响应缓冲；控制字符转义可使 wire JSON 超过32MiB，不能把合法转义键按原始 JSON 长度截断。压力失败仍返回503，不发布部分快照。提供方只记录失败异常类型，排查时使用自有实例的内存/数据库指标，不能记录原路径或异常数据。

独立向量：Student 空集 digest=`ff2e208171ab927e23e3894adebb96edf084018383fe07a2b09ceed466d93486`；按 UTF-8 顺序 `uploads/A.jpg,uploads/a.jpg,uploads/中.jpg,uploads/\uE000.jpg,uploads/😀.jpg` 的 digest=`a19c6f14588e50a132f97232022a34a0243eb9e441f96fbe0e26863a4a4628f0`（\uE000 表示该实际字符）。

## 专属服务身份与配置

沿 [ADR0014](../adr/0014-mistake-student-local-service-identity.md) 的本地受控 RS256 模式，StorageReferences 使用独立密钥与 `storage.references` scope，不借 Mistake signer 或最终用户 JWT。issuer=`urn:ruoyu:storage-audit`、audience=`urn:ruoyu:storage-references`、subject=`ruoyu.admin.storage-audit`。RSA 至少2048位，JWT iat/nbf/exp 与60秒寿命、5秒skew共同校验，未知kid拒绝。所有能力关闭时仍必须认证。

三个 provider 的 `StorageReferences:Enabled` 默认 false，仅接受 bool；`Issuer/Audience/Subject` 使用上述固定默认，可显式配置非空无空白值；`PublicKeys:<index>:KeyId/PublicKeyPath` 是唯一kid公钥ring。拒绝 private PEM、弱键、重复kid、配置中的 PrivateKey 值；开启必须有有效ring。部署同时保留 current/next 公钥完成 overlap 后再撤旧。公钥只读 mount；只有 Admin 持私钥。

Admin 的 `StorageReferences:Enabled` 默认 false；启用必须提供 `KeyId/PrivateKeyPath` 与 `Providers:student|mistake|homework:BaseUrl` 全部三个 HTTPS 根 URL，不接受 query/fragment/userinfo/任意路径。私钥0600只读mount；启动拒绝可被group/other访问的私钥。只签上述精确POST/GET，不签任意路由。使用正常 CA/SAN/有效期校验且不跟随 redirect，不设置 TLS bypass 或全局信任；配置错误不能使用旧 offset/gRPC fallback。

## 持久化、升级与恢复

三个自有数据库的 storage_reference_snapshot 保存 owner/provider/version/UTC capture+expiry/coverage/完整 JSONB keys/count/digest。

这是三个provider自有库内相同表的结构权威（无跨库FK，全部NOT NULL、无列default/identity）：

| 列 | PG类型 |
|---|---|
| snapshot_id | uuid，PK_storage_reference_snapshot |
| requester/provider/version/coverage/sha256 | text |
| created_at/expires_at | timestamp with time zone |
| keys | jsonb |
| entry_count | integer |

唯一PK覆盖snapshot_id；IX_storage_reference_snapshot_expiry为expires_at普通btree。guard_storage_reference_snapshot由trg_reference_snapshot（BEFORE UPDATE/DELETE每行）与trg_reference_snapshot_truncate（BEFORE TRUNCATE每语句）调用。guard只允许DELETE已到期行，不允许UPDATE/TRUNCATE；guard/schema冲突不能静默重建后放行。DDL与验证实现在Common StorageReferenceSchema，三provider分别拥有自己的事实。

PK/index/columns/function/trigger 必须精确匹配；unknown、缺 guard、RLS、坏旧结构在修复或服务启动前拒绝。UPDATE/TRUNCATE 禁止；DELETE 仅允许已经到期的审计快照。到期不释放任何业务 source snapshot、receipt、attempt 或永久 pins。

Student 增加 `20261003030000_AddStorageReferenceSnapshots`；Mistake exact已知 schema1–9 在启动时自动升级至10及之后的当前目标（见[部署说明](../../src/services/ruoyu.mistake/docs/development/Deployment.md)），不放宽未知结构拒绝；Homework 沿现 initializer 建新表并精确拒绝坏已有表，不引入全模块迁移。Common initializer 执行声明式DDL时把JSON/function中的字面量大括号从EF参数格式中转义，传到PG的原DDL与 annotation 默认 `{marks:[],version:1}`不变。

Admin 新EF migration `20261003030002_AddReferenceObservations` 在原 exact baseline 后追加 Run 的 ReferenceContractVersion/ReferenceSnapshots nullable text。合法无history legacy先验证原baseline、stamp，再升级；已有exact旧history prefix允许升级，unknown/缺失baseline/结构冲突仍拒绝。旧Run与记录不回填冒充新版本，保存三份metadata的非空历史不能 Down 丢失。

备份使用各自整个数据库的 pg_dump，包含业务全部状态与审计快照/Run，恢复到新的自有PG15数据库，不仅导出keys。先比对所有表事实、迁移history、guards，再用真实Host读取同UUID各页/摘要及Admin报告；到期页仍返回410。对象存储保持原bytes与所有历史候选，恢复不清理pins。凭据/原始dump只放0700目录、0600文件，不写Issue或日志。

## 实际消费者与观察语义

Admin shared collector顺序收齐三份合法metadata与全部页，校验身份/版本/coverage/UTC有效期/边界/排序/唯一/count/digest/false permit，再允许worker S3 list。任一HTTP错误、TLS/redirect/timeout/cancel、坏JSON或不全页均 Run Failed/取消终态，列举之前失败。实际S3列举失败也失败，不能吞成空成功。完整扫描在一个短DB事务中提交全部新观察与完成Run；失败回滚本轮新观察。

新 OssAuditRecord.Status=3 `UnreferencedObservation`，中文“未观察到引用”。旧0/1/2保留历史原意，不升级为删除许可。Run 保存三方完整metadata和v1；兼容 NewZombieCount 字段在新Run仅表示新增观察数。视图没有选择/删除/批量清理；历史Pending仍可按既有ignore记备注，status3不可ignore。单条所有0/1/2/3和非空批量（含部分/全未知ids）都走共同collector：失败502 references_unavailable，完整v1为409 cleanup_not_authorized；零Delete/Copy/审计record删除。未知单条404、空batch400。startup旧Homework正则清理和旧桶记录清理停止，历史原样保留。

扫描只包含 uploads/mistakes，跳过现有推导缩略图规则；Questions/Documents没有完整引用来源不纳入。scan后新增真实引用不会被物理删除；观察仅代表capture。该协议不承诺跨数据库原子点、writer-collector删除栅栏、SourceReleased、history GC、物理删除或独立恶意DB/OSS管理者约束。

## 部署、回退与验证

仅在自有隔离实例升级provider数据库→部署新consumer→配置专属信任与正常TLS→显式同开报告能力；默认不开共享栈。不接管生产资源。关闭能力保留全部数据，provider认证后503；不得滚回旧destructiveconsumer作为清理路线。先停旧direct mover/manual CompleteReview及外部破坏性StorageAudit再测试真实来源链路，pins永不作为permit。

验证包含三方全集各组件、实际正反交接、0/1/499/500/501/多页/100000/32MiB边界、跨页writer/两实例/重启、真实取消/DB失败、坏持久行、正常TLS/RS256轮换、actual Admin worker/controller/UI、全provider故障/S3失败/零副作用、exact升级与完整pg_dump恢复。单测故障替身与真实部署证据各自说明，旧绿色结果不替代联合验收。

```bash
cd src/services/ruoyu.student/src
dotnet build Ruoyu.Study.Student.sln --configuration Release
dotnet test Ruoyu.Study.Student.sln --configuration Release
# Mistake/Homework 在各自 src 目录使用实际同名 solution。
# 自有连接仅通过受限环境提供 STUDENT_SCAN_TEST_CONNECTION、
# MISTAKE_*_TEST_CONNECTION、HOMEWORK_REFERENCE_TEST_CONNECTION。
```

仓库验证沿 `tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration`；跨仓Admin使用其Release build/test、真实PG migration与frontend npm ci/build/test。机器证据使用 `{metadata,pages}` 传给 `python3 docs/integrations/validate-storage-references-v1.py <evidence.json>`；可传三组数组检查固定provider集合。联合发布证据在PR固定双方不可变head、镜像digest、配置摘要和实际AC结果，不把路径或秘密公开。
