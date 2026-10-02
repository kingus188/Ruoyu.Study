# 上传记录修订与对象发布

学生可在已有上传记录中追加或移除图片、标记退回、重置状态及清理审核后空记录。当前 UploadStatus 只有 Pending=1、Processing=2、Returned=5；不定义历史文档中的 UnderReview/Failed，也不将错题审核状态移入 Student。

## 新对象键与发布边界

`UploadImagesAsync`、`UploadImagesFromStagingAsync`、`AppendImagesToRecordAsync`、[RotateUploadImageAsync](./ImageRotation.md) 共用新键规则：

```text
uploads/{studentId}/{yyyy}/{MM}/{dd}/{recordId}/image_{randomGuid:N}.jpg
```

每次对象写入生成独立随机 GUID，目录前缀不变。不得以数组 index、剩余 count 或 record.Version 作为文件内容身份，也不采用先 Exists 再 Put 的占用检查。OSS Upload/Copy 通用接口保持现有语义，仅 Student 为这些入口分配新键。旧路径继续读取，无数据库迁移/批量重命名。

首次上传与 staging 提交保持同批次/跨批次 SHA-256 去重。现有 clientHashes 只是优化输入，不是可信 content revision。追加按 `recordId + studentId` 查询、拒绝 Processing，保留已有顺序和 Type，新图按输入顺序以 mistake 类型追加，指纹 index 从原数量开始；状态重置 Pending 后入分析队列。删除中间图后 count 变化不会使追加覆盖剩余对象。

记录与指纹在一次 SaveChanges 中发布。来自 staging 的 Copy 不等于数据库发布，去重失败、OSS/仓储失败与提交结果未知时保留 staging 输入；只有 Save 正常返回后才尽力清理 staging。清理失败不撤销已提交事实。

| 阶段 | 数据库与对象 | 对调用方的表达 |
|---|---|---|
| 参数/去重失败 | 无候选发布，staging 保留 | 既有 Success=false/重复信息 |
| 下载/Copy/Upload/仓储失败，未尝试 Save | 丢弃 tracked 更改，仅独占未提交候选可清理；旧图/staging 保留 | 三条上传入口沿用抛异常；旋转 false |
| Save 抛错、Version 冲突、响应未知、请求中断 | 不推定 rollback；旧图/staging/候选保留，fresh scope 确認 | 既有异常/false，不能据此删对象 |
| Save 成功 | 当前记录和指纹原子发布新路径 | 正常成功 |
| 提交后 staging cleanup 失败 | 已发布对象保留，staging 可留并有 Warning | 成功 |
| 提交后 queue 失败 | 已提交事实和新对象保持，记录 post-commit Warning | 沿用抛异常；客户端重读事实，不推定未提交 |

失败分支通过 UnitOfWork.DiscardChanges 清除 EF tracker，防止未发布操作被同 scope 后续 Save 误提交。未尝试 Save 的独占候选清理异常/拒绝有结构化 deferred-cleanup 观测；已尝试 Save 的候选观测原因为 CommitOutcomeNotConfirmed。未知结果优先保全，允许孤儿对象，不主动删除旋转旧图。

## 其他修订行为

- `RemoveImageFromRecordAsync` 按学生及索引查询并拒绝 Processing。移除最后一张会删除整条记录；其他图片保留顺序，沿用既有指纹/OSS 清理语义。
- `RemoveImagesFromRecordAsync` 按指定路径批量移除，空记录删除；管理员方法使用既有管理边界。
- `MarkUploadRecordAsReturnedAsync` 拒绝 Processing，更新 Returned、Comments 与可选 ReturnReason。
- `ResetUploadRecordStatusAsync` 与管理员重置更新目标状态；Pending 重新入队。
- `CreateReturnedRecordAsync` 使用已有对象路径，计算真实 hash，以既有 operationId/payloadDigest 保证 Created/Replayed/Conflict/Failed，下载失败零写入；本操作不分配来源写入新键。
- `DeleteUploadRecordAfterReviewAsync` 保留仍有图片的记录，空或不存在视为成功。Mistake 的处理后移除/幂等 tombstone、指纹 SET NULL 语义见[集成入口](../../Integration/Mistake/README.md)。

COW 本身不定义来源冻结。显式取得后的内容/删除冲突与所有 Student 对象清理的受锁引用保护见[来源快照](../../Integration/Mistake/SourceSnapshot.md)，普通未取得记录保持原状态/修订语义。多 region 幂等、目标复制与跨服务 Saga 不在这些来源写入口内。

## 消费兼容与验证

Portal、Mistake、外部 Ruoyu.Admin 的路径/引用按区分大小写的 opaque 对象键使用，不解析 upload_index 或 GUID 取得业务身份。编辑后重读记录；storage audit 不得因当前 record 换了路径就强清保留旧图。在完整活跃/在途引用协议交付前不以本能力开启旧图 GC。

`ImageObjectWritesPostgresTests` 验证四入口、删除中间图后追加、连续旋转、故障/取消/未知 commit、postcommit queue/cleanup 失败和真实 PG Version 竞争。`Services/ImageUploadDomainServiceTests` 与仓储测试保留既有修订回归。真实事务验证必须配置自有 PostgreSQL 15 的 STUDENT_SCAN_TEST_CONNECTION，fixture 创建随机独立数据库，严禁共享业务库试写。

```bash
cd src/services/ruoyu.student/src
dotnet build Ruoyu.Study.Student.sln --configuration Release
dotnet test Tests/Ruoyu.Study.Student.Domain.Tests.csproj --configuration Release
```

仓库级执行 `./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration` 和 `python3 tests/documentation/check_docs.py`。无新 secret/schema/部署设置；回滚风险及保全要求见[旋转文档](./ImageRotation.md#验证与回滚)。

## 数据库来源内容修订

`ContentRevision` 与 `Version` 分开。数据库 BEFORE INSERT/UPDATE 触发器是唯一持久化权威，覆盖当前 EF 仓储、后台 worker、原生 SQL 和不认识新字段的旧 binary。INSERT 总分配非零新 UUID；UPDATE 比较 StudentId、有序 `(Path, Type)` 与有序 ImageRotations，真实变化分配新 UUID，否则保留 OLD UUID，包括写方试图伪造该字段时。路径与类型按大小写敏感值比较；A→B→A 是两次发布，不是回到旧 identity。

投影沿既有 reader：对象数组、字符串数组、JSON 字符串及非 JSON 单路径，缺 type 默认 mistake，无效元素/空白 path 被忽略，空白遵循 .NET Unicode 空白集合；属性顺序和序列化空白不改变内容。rotation 忽略非数字元素，数字必须是现有 reader 能读取的 Int32，非法值使写入或升级失败。Comments、ReturnReason、Status、UpdatedAt、Version 与 ProcessingEnteredAt 不属于内容。零度旋转不发布新身份。

EF 将字段标为数据库生成且禁止应用写入；成功 SaveChanges 的 RETURNING 值同步至原 domain model 的 ContentRevision/Version，使首次上传、append、returned 及分类 worker 的第二次 Save 使用真实提交值。失败不返回假成功身份；未知 commit 仍按上述对象保全约束处理，并由 fresh scope 重读确认。读取详情、分页、processing/scan 与所有返回 Record 的 HTTP 响应统一新增 `contentRevision` UUID 字符串，旧 consumer 可忽略该字段。

它只标识当前来源描述，不验证对象字节永远不变，不保留历史、不冻结 Processing、不提供租约、条件移除或 exactly-once。普通乐观并发 Version、scan cursor/fence、SHA-256 去重身份均不能替代它。后继来源协议必须再定义条件检查；仅凭读到的 revision 不可无条件移除。数据库升级/回退见[迁移说明](../../database/migrations.md)。
