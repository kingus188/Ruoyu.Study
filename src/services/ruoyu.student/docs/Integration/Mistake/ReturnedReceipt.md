# 历史退回回执

Student 提供原退回创建载荷的只读确认，独立于当前 Upload Record。仅读已有 [returned_record_operation](../../database/tables/returned_record_operation.md) 原行，不读取当前记录或 OSS，不写入、回填、重建、缓存或新增 schema。

## HTTP 合同

`GET /api/integrations/mistake/returns/{operationId}/receipt`

operationId 必须非空、最多 128 个字符，只允许 ASCII 字母、数字及 `.`、`_`、`:`、`-`；不是授权凭据。路由始终要求本地 `MistakeService` RS256 服务身份和 `uploads.return`，沿[服务身份](./ServiceIdentity.md)的 issuer/audience/subject/kid、最长 60 秒寿命及轮换规则。strict 兼容开关与来源快照开关均不能关闭认证。认证先于输入验证：匿名、用户 admin 或非法 token 为 401，合法服务缺 scope 为 403，均零业务访问。

成功为 `200 {success:true,data:{operationId,studentId,uploadRecordId,createdAt,payloadDigest,digestVersion}}`。前三项是原操作身份，createdAt 是原时间的 UTC 毫秒字符串；payloadDigest 是原行保存的 64 位小写 SHA-256，digestVersion 固定 `returned-payload-v1`。不返回当前 Record、图片列表、备注、原因、JWT 或签名 URL。

| 条件 | HTTP / errorKind |
|---|---|
| 原行存在且完整 | 200，同一原回执 |
| 未提交、不存在、旧调用方未携带 operationId | 404 / `return_receipt_not_found` |
| 非法 operationId | 400 / `invalid_operation_id`；缺失路径由路由层处理 |
| 非法摘要、空学生身份、零 recordId、无效时间 | 503 / `return_receipt_unavailable` |
| 数据库不可达、缺表或查询故障 | 503 / `return_receipt_unavailable` |
| 请求取消/断开、数据库查询取消 | 传播取消，不包装为成功或 404 |

业务错误固定为 `{success:false,errorKind}`，不包含连接信息、载荷或异常细节。RequestAborted 下传 EF/Npgsql，取消不持久化进度；不保证非取消型既有依赖瞬时停止。

## 唯一持久语义与边界

The receipt reads the committed operation row and returns its original student, record ID, digest and time across restarts and strict-mode changes. Editing or deleting the upload record preserves this receipt.

回执只确认原载荷创建曾提交，不证明记录仍存在、图片可读、完整 reverse 完成、snapshot 可释放或可 GC，也不抵抗有权改写数据库/OSS 的外部 writer。摘要是载荷身份，不是图像字节 hash。

消费者须持久保存原 operationId 与完整请求，计算预期 v1，核对全部身份/版本/摘要及可信 HTTP/TLS。404 只证明查询时无行；未知结果保持 Unknown/未完成，不能删图或另造第二业务操作。匹配回执不授权重建已消费记录。

## returned-payload-v1 算法与固定向量

The legacy writer hashed studentId, comments, returnReason and then each image entry’s path and type in order. Each segment consisted of its decimal .NET UTF-16 length, `:`, the original string and `|`. Null comments and reasons became empty strings. The writer preserved order, duplicates, case and Unicode without normalization, encoded the result as UTF-8 without a BOM using .NET replacement fallback, and stored the lowercase SHA-256 hex digest.

向量一：studentId=`s`，comments=null，returnReason=null，images=`[{path:"uploads/A",type:"mistake"}]`。空串与 null 等价。

```text
1:s|0:|0:|9:uploads/A|7:mistake|
407a1f76d8e7719465e2149ae854c71fabbbea3da62ffacede9cde2356cdf80c
```

向量二：studentId=`学😀`，comments=`备注:|😀`，returnReason=`退回中文|:`，有序 images=`[{path:"uploads/猫😀:|.jpg",type:"MiStAkE"},{path:"uploads/a.jpg",type:"mistake"},{path:"uploads/猫😀:|.jpg",type:"MiStAkE"}]`。

```text
3:学😀|6:备注:|😀|6:退回中文|:|17:uploads/猫😀:|.jpg|7:MiStAkE|13:uploads/a.jpg|7:mistake|17:uploads/猫😀:|.jpg|7:MiStAkE|
141ae46614cbe29dcd08b781eb417f749ab49822e12d7faa3f387ae14f919153
```

Segment lengths count UTF-16 code units. Length prefixes delimit even strings containing unescaped separators.

## 发布、兼容与回退

Student retains both GET endpoints for existing operations. The receipt endpoint always requires an authenticated service identity. The creation POST is retired. Follow the [deployment guide](../../development/Deployment.md) for TLS and key rotation. Keep digests, paths, comments, tokens, URLs and keys out of logs.

## 验证

`ReturnedReceiptTests` covers invalid rows, cancellation and repository isolation. `ReturnedReceiptPostgresTests` covers receipt stability after edits, deletion and restart, read-only SQL, missing or invalid rows, database failure and query cancellation over HTTPS with PostgreSQL 15. `MistakeServiceAuthenticationHttpTests` covers authentication, scopes, key rotation and retired write routes.

```bash
cd src/services/ruoyu.student/src
dotnet build Ruoyu.Study.Student.sln --configuration Release
dotnet test Ruoyu.Study.Student.sln --configuration Release
```

`STUDENT_SCAN_TEST_CONNECTION` 只指向可创建/删除随机库的任务自有 PG15 admin，不能指向共享业务库。缺连接的 PG skip 不代表通过。仓库检查沿 `tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration` 和文档 checker；无前端变更。
