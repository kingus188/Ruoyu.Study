# 来源条件消费与历史交接回执

Student 将同一 acquired snapshot 的全部精确 Type==mistake 位置原子消费，并保留不可变原回执。当前来源的存在不决定原结果，原快照与源/目标键永久受保护。消费方完整封口与唯一编码在[Mistake SourceHandoffs](../../../../ruoyu.mistake/docs/modules/SourceHandoffs.md)，数据关系在[receipt表](../../database/tables/source_handoff_receipt.md)。

## 始终授权的合同

PUT/GET /api/integrations/mistake/uploads/{sourceId:guid}/snapshots/{revision:guid}/handoff 始终要求 MistakeService RS256 与独立 uploads.handoff。strict、snapshot、handoff 开关关闭均不能匿名；用户 admin 不替代服务身份。精确无query GUID路由签发、kid/issuer/audience/sub/时间/ring/TLS沿[服务身份](./ServiceIdentity.md)。

PUT body 只有 snapshotId、groupsDigest、targets[]；每目标 sourcePath/targetKey/length/sha256。来源/revision/snapshot非零；targets恰覆盖manifest全部distinct mistake原路径，每路径一次，按Ordinal；hash/group digest为64 lowerhex，长度非负且匹配服务器snapshot。目标键只能属于同source/revision的非零attempt original。Student 信任 Mistake 对封口组集合的 groupsDigest 声明，不跨库验证 Mistake groups；独立核验来源内容和每个真实目标字节。

首次201，相同完整 canonical replay200且不重复OSS/current访问，不同canonical409。新操作开关关闭503；未知snapshot404、stale/current/content/目标身份冲突409、目标不可读或实际字节校验失败503、依赖/坏持久row503、非法条件400。不匹配GUID路由404。历史GET原receipt200或尚无receipt404，错误不伪造null成功。取消传播。

原receipt返回receiptId、operationId、sourceUploadId/contentRevision/snapshotId/studentId、groupsDigest/payloadDigest/digestVersion=source-handoff-v1、DB UTC committedAt、recordDeleted/remainingImageCount/resultingContentRevision。它证明原提交结果，不描述当前record。GET不查询当前记录/OSS、不重建receipt；保存的完整canonical、targets及绑定损坏时503。

## 原子消费与永久归档

同canonical历史receipt查找优先于新开关/current检查。新提交用fresh context显式事务，snapshot和当前来源行锁、同exact-key publication锁；绑定原ContentRevision/student/有序Path/Type/独立rotations，普通metadata/status变化不改变内容身份。锁等待5秒、操作期限30秒；完整Download全部目标并计算真实长度/SHA256，取消/失败回滚。

同事务写唯一receipt和精确投影：全部mistake位置移除；同path homework/custom与其它type位置、原顺序/重复全部保留。rotations独立list保持原样，metadata不重置。剩余非空由现内容trigger生成新ContentRevision；为空写removal tombstone并DELETE、fingerprint经SET NULL保留。此入口不调用legacy按路径粗删，不做S3Copy/Delete。

freeze只在有acquired snapshot但无对应已提交消费receipt时有效。receipt提交后旧snapshot成为Archived Protected Snapshot：原manifest/keys不变，当前内容可以继续合法编辑/删除/过期清理；新revision取得新snapshot重新freeze。历史学生owner不变，退休recordId不能INSERT复活，新上传必须新GUID。

取消/tx失败无部分receipt/消费；COMMIT响应未知由同payloadPUT/历史GET确认。current已合法变化/删除后原PUT/GET仍是原receipt，不造第二份、不消费新revision。禁用只拒绝新消费，历史始终可信可读。

## 最后数据库与清理守卫

移除snapshot到当前记录的RESTRICT FK，保留receipt→snapshot RESTRICT FK与snapshot immutable/DELETE/TRUNCATE guards。receipt INSERT验证原manifest/current/完整targets/canonical，deferred guard验证事务最终精确投影/新revision或墓碑+delete。remaining非空的结果revision只允许事务内一次补全，其它修改/删除/TRUNCATE拒绝；未完成intent不能COMMIT。active来源TRUNCATE被拒，历史owner/退休ID约束覆盖旧SQL/EF写方，不使用连接级绕过标志。

SourceObjectProtection 精确引用检查同时包含所有当前logical refs、所有snapshot.object_keys和receipt.target_keys；archive不释放pin，DB不可读/锁失败时拒绝物理清理。数据库不认证DB凭据主体，也不在SQL中验证S3字节；恶意独立DB/OSS管理员与旧持S3凭据进程不属于此保证。

正规AddSourceHandoffReceipt迁移、EF snapshot、盖章修复与并发initializer共用同一SQL；启动重复初始化不会恢复旧FK或永久current冻结。有receipt禁止Down/旧binary/helper回退；先停写、完整dump/restore并保留桶及所有guards。配置 Student:Integration:Mistake:SourceHandoffsEnabled 严格bool默认false，true要求有效ring；运维见[部署](../../development/Deployment.md#来源交接启用与恢复)。

## 验证策略

Student SourceHandoffPostgresTests 覆盖混合/重复/Unicode投影、独立rotations、历史当前变化/删除、取消/unknown commit、并发唯一receipt、raw SQL部分提交和不可变/退休/active guards、始终认证和off重放、并发initializer。两个服务真实同ownedS3/HTTPS/RS256联合验证由Mistake SourceHandoffS3Tests承载；现有snapshot/mutation/cleanup/returns回归继续执行。

在src/services/ruoyu.student/src运行dotnet build Ruoyu.Study.Student.sln --configuration Release和dotnet test Ruoyu.Study.Student.sln --configuration Release；专项PG及真实dump输入沿[SourceSnapshot验证](./SourceSnapshot.md#验证)。只使用自有随机数据库和桶。
