# 部署与运维

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 配置项

### 配置加载策略

Student 服务采用 Consul KV 作为共享基础设施配置源，与 Doctheca（原 DocLibrary，已迁出，ADR-0012）/ Homework 服务保持一致。启动时通过 `AddRuoyuConsulConfiguration` 从 Consul 加载 PostgreSQL 连接信息、OSS 配置等共享参数；`start.sh` 仅传递 Consul 地址和服务标识（数据库名），不再硬编码连接串或凭证。

Student 可部署在独立的局域网宿主机。调用方通过 Consul `config/ruoyu/service-endpoints.json` 中的 `StudentService:Url` 访问其 host 映射端口，不依赖 Docker 容器名解析。

> **HTTP 监听端口固定为 5005**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过配置键 `Endpoints:Http` 读取，启动脚本也不再注入 `Endpoints__Http` 环境变量。host 端口映射通过 `start.sh` 的 `Port` 变量控制（`-p ${Port}:5005`）。

启动顺序：
1. 从 `appsettings.json` 读取 Consul 连接参数（Host/Port/Token 等）
2. 从 Consul KV `config/ruoyu/` 前缀加载共享配置
3. 使用 `SharedPostgreSqlConnectionStringFactory` 组装连接串
4. 环境变量优先级高于 Consul（用于临时覆盖）

### Consul 配置节

```json
{
  "Consul": {
    "Host": "192.168.100.10",
    "Port": 8500,
    "ServiceName": "Ruoyu.Study.Student",
    "KvPrefix": "config/ruoyu",
    "TimeoutMs": 3000,
    "RetryCount": 3,
    "EnableCache": true,
    "CacheDirectory": "./data/consul"
  }
}
```

### 从 Consul 获取的共享配置

| 配置键 | 说明 |
|--------|------|
| `PostgreSql:Host` | PostgreSQL 主机地址 |
| `PostgreSql:Port` | PostgreSQL 端口 |
| `PostgreSql:Username` | PostgreSQL 用户名 |
| `PostgreSql:Password` | PostgreSQL 密码 |
| `Oss:InternalEndpoint` | 后端实际连接的 S3/SeaweedFS 地址（`host:port`） |
| `Oss:InternalSecure` | 内部 S3 连接是否使用 HTTPS |
| `Oss:AccessKey` | OSS Access Key |
| `Oss:SecretKey` | OSS Secret Key |
| `Oss:BucketName` | OSS Bucket 名 |
| `Oss:PublicBaseUrl` | OSS 预签名公共基础 URL（当前为 `https://ry.zhoufan.asia/oss`） |

### 服务本地配置

| 配置键 | 说明 | 来源 |
|--------|------|------|
| `Database:Name` | 数据库名（`ruoyu_study_student`） | 环境变量 / appsettings.json |
| `ConnectionStrings:StudentDb` | 连接串兜底（开发环境） | appsettings.json |
| `FingerprintCleanup` | 指纹清理配置 | appsettings.json |
| `Lexarbor:BaseUrl` | Internal Lexarbor base URL, with a five-second request timeout. An empty URL leaves the catalog unavailable. | Consul / 环境变量 / appsettings.json（空默认值） |
| `Lexarbor:SupplementaryBookId` | Lexarbor 补充词书 ID，必须与 Lexarbor 的 `MeaningSubmissions:BookId` 相同；不出现在计划书单中，也不能作为计划范围（ADR-0027）。空 = 不过滤 | Consul / 环境变量（`Lexarbor__SupplementaryBookId`）/ appsettings.json（空默认值） |
| `Lexarbor:ApiKey` / `Lexarbor:Integration:ApiKey` | Scoped keys for catalog and optional notebook calls. See [Lexarbor business API keys](#lexarbor-business-api-keys). | Student deployment secrets |
| `LoginQuoteAi:ApiKey` / `BaseUrl` / `Model` | 登录页激励语的可选 AI 候选生成（OpenAI 兼容；未配置时只能手动添加），见 [Login Quotes](../modules/LoginQuotes.md#configuration)；`start.sh` 默认沿用 `VL_*` | 环境变量（`LoginQuoteAi__*`，由 `LOGIN_QUOTE_AI_*` / `VL_*` 传入） |
| `VocabularyPhotoImport:*` | 生词本拍照导入（默认关闭），见下文 [Photo import](#photo-import) | 环境变量（`start.sh` 由 `VOCAB_PHOTO_IMPORT_*` 传入） |
| `Doctheca:BaseUrl` | Doctheca 内部 API 基地址（含 PathBase；教材录音，ADR-0021；内网匿名调用，JSON 5 秒、字节等待响应头 40 秒，不带凭据；空/非法 = 未配置，`/api/textbook-audio/*` 返回 503 `TEXTBOOK_AUDIO_UNAVAILABLE`）。需 Doctheca ≥ v0.1.2、内部 S3 配置完整，且公网入口屏蔽 `/internal/*`（内部 API 始终开启，无需开关），见[教材录音](../modules/TextbookAudio.md#deployment-requirements) | Consul / 环境变量（`Doctheca__BaseUrl`）/ appsettings.json（空默认值） |

> HTTP 监听端口固定为 5005，不再通过 `Endpoints:Http` 配置。

### 启动脚本与跨主机地址

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `CONSUL_HTTP_ADDR` | `192.168.100.10:8500` | Consul HTTP API 地址；仓库值是示例内网地址，部署时替换为实际地址 |
| `CONSUL_TOKEN` | （空） | Consul ACL token（启用 ACL 时必需） |
| `Database__Name` | `ruoyu_study_student` | Student 数据库名 |
| `Port` | `5005` | host 端口映射 |

`start.sh` 使用 Docker 默认 bridge 网络，不再创建或加入 `ruoyu-net`，也不再通过 `host.docker.internal` 访问 Consul。部署时必须保证容器能访问 `CONSUL_HTTP_ADDR`、Consul 中的 PostgreSQL 地址和 `Oss:InternalEndpoint`。

调用方使用以下共享配置：

```json
{
  "StudentService": {
    "Url": "http://192.168.100.10:5005"
  }
}
```

仓库地址仅为示例。Consul 初始化脚本使用 `cas=0`，修改 seed JSON 不会覆盖已有实时 KV；迁移时必须同时更新 live KV。Mistake、User Portal API、Teacher Portal API、Admin Portal API 和 Assistant Portal API 在启动时读取该配置，更新 live KV 后需要逐个重启并检查。

部署后的冒烟检查应在 Student 目标宿主机上通过 host 映射端口访问，默认地址为 `http://127.0.0.1:5005/health`；跨服务业务验证见 [`docs/deploy-test/`](../../../../../docs/deploy-test/README.md)。

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5005（容器内固定） | HTTP | 学生服务唯一端口（gRPC 已下线） |
| host 映射端口 | — | host 访问容器服务的映射端口（`start.sh` 的 `Port` 变量，`-p ${Port}:5005`） |

> 协议策略遵循 [ADR-001](../overview/ADR-001-student-webapi-only.md)：WebAPI-Only，gRPC 端口 5005 已于 2026-07-12 转为 HTTP。

### 指纹清理配置

```json
{
  "FingerprintCleanup": {
    "IntervalHours": 6,
    "CompletedRetentionDays": 30,
    "FailedRetentionDays": 7,
    "ReturnedRetentionDays": 30,
    "StalePendingRetentionDays": 7,
    "BatchSize": 500
  }
}
```

## 健康检查

- `GET /`：返回服务状态字符串。
- `GET /health`：执行包含 PostgreSQL 的健康检查，成功时返回 `Healthy`。
- 跨主机切换后，应从每个调用方宿主机或其 Docker 网络访问 `http://<student-host>:5005/health`。

## 数据库备份与恢复

部署 Processing 游标读取时，先备份 Student 数据库并发布 Student（其启动过程应用 `AddProcessingScanFence` 迁移），核验 `/api/uploads/processing/scan` 成功后再发布 Mistake。反序期间 Mistake 轮询会显式记录读取失败并在下一轮重试，不能自动退回旧 offset 分页。旧 Mistake 仍可调用保留的 `/api/uploads/processing`。迁移不会删除已有上传记录；需要恢复旧应用时保留新增可空列与触发器。数据库结构回退须先停写、备份并停用新消费者。

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student | gzip > backup_student_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_student_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_student
```

## 常见问题排查

### 文件上传失败

1. 检查 Consul 中的 `Oss:InternalEndpoint`、`InternalSecure`、AccessKey 和 SecretKey。
2. 从 Student 容器所在宿主机验证实际 SeaweedFS 地址可达。
3. 在 SeaweedFS 所在宿主机检查服务状态和磁盘空间。

## Mistake 本地服务认证部署

wire 合同、启动配置键与失败关闭见 [服务身份](../Integration/Mistake/ServiceIdentity.md)。`start.sh` 可选读取 `STUDENT_SERVICE_AUTH_ENV_FILE`（部署者文件，0600）与 `STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR`（绝对目录），将公钥目录只读挂到 `/run/ruoyu/mistake-public-keys`，env 只填写路径与公共 trust 参数。两个参数需同时提供，脚本在停止原容器前验证其存在。示例文件内容：

```dotenv
Student__Integration__Mistake__RequireAuthentication=false
Student__Integration__Mistake__PublicKeys__0__KeyId=mistake-v1
Student__Integration__Mistake__PublicKeys__0__PublicKeyPath=/run/ruoyu/mistake-public-keys/mistake-v1.pem
```

部署目录 0700，env/密钥文件 0600；Student 不接收私钥。先发布 strict=false 的验证能力，再配置 Mistake signer 并通过真实 TLS 调用验证，核对 Worker/审核/归属查询与所有外部消费者、Mistake 入站授权后，再将 RequireAuthentication=true 并重启 Student，验证匿名旧回调 401。普通健康检查不证明认证已启用。真实共享环境的升级与强制启用须由该部署的父级任务协调。

轮换先向 ring 添加新 kid 公钥并重启 Student，再切换 Mistake signer kid/private 并重启；等待至少 65 秒（60 秒 TTL+5 秒 skew）后撤旧公钥并重启 Student。提前撤旧会拒绝旧 JWT；恢复仍许可的旧公钥并重启可回退，Student 不从 token URL 获取钥匙。

应用版本回退先停领取和依赖 Student 的写操作，再回到验证过的旧版本并显式恢复兼容开关；保留 operationId 和墓碑等业务数据。兼容回退属于撤回安全启用，不能当作认证验收成功。隔离演练命令见 [部署验证](../../../../../tests/deployment/README.md)。

## 来源快照启用与回退

新增本地启动开关 `Student__Integration__Mistake__SourceSnapshots__Enabled=false`（默认）。wire/错误与 always `uploads.snapshot` 见[来源快照](../Integration/Mistake/SourceSnapshot.md)。非法 bool、true 无有效服务公钥 ring 启动失败；必须正常 TLS/CA/SAN，不能用用户 admin JWT 或匿名兼容开关绕过。

本能力可在自有隔离 PG/对象字节 fixture 演练，当前没有启用共享环境 capture。正式启用前：部署具备新 schema/guards 和 SourceObjectProtection 的 Student 写/删除实例；停止旧 Mistake polling direct movers、legacy/manual CompleteReview 与其它直接改写/移除源对象者；停止破坏性外部 StorageAudit，采用已接线的SourceIntake/Targets/Returns与完整SourceHandoffs（受管消费方现为外部仓库 Emenda；该能力族在平台侧已随 ADR-0031 退役，存量数据只读遗留）；共享固定消费者升级仍单独协调。当前旧 Worker/客户端不因该开关自动升级。外部 Admin 的有上限 GetAllUploads 与不区分大小写比对不能证明完整 refs，不允许据此开 GC。

禁用仅拒绝 PUT，已有 GET、pins、数据库active freeze/immutable guards 和受锁对象删除持续生效。状态 reset 或重启不释放来源。没有 TTL/ack/release 清理通道。有任何快照时 Down 拒绝；不能回退旧 Student 删除 helper 或旧 direct movers，不能删表、清 pin 或假确认。仅在无快照、停用相关写/消费者且完成备份的维护窗口内受控回退 schema。恢复采用包含新表/原来源/函数及触发器的已验证备份，并保留对象桶；恢复期间相关 writer 继续停机，fresh GET 与删除拒绝验证后才恢复支持 guards 的版本。

启动串行锁覆盖 schema 发现/盖章/收敛，部署须评估等待并预先备份。专项连接必须为自有 PG15 admin：`STUDENT_SCAN_TEST_CONNECTION`；实际 pg_dump/restore case 还需 `STUDENT_SNAPSHOT_TEST_PG_CONTAINER`。fixture 创建/删除随机库，不试写共享业务库。

## 来源交接启用与恢复

Student__Integration__Mistake__SourceHandoffsEnabled=false是严格bool启动快照，true须有效本地RS256公钥ring；PUT/GET始终uploads.handoff，兼容与snapshot开关不降低认证。先停全部相关writer与旧helper，备份完整Student库并在自有PG15恢复核对，再发布M16/initializer/newguards与正常TLS可信provider，最后接线MistakeM9并启用自有验证。shared栈/外部消费者rollout不是隔离通过的结论。

新消费只从同acquired身份和真实全部targets证明原子位置投影；mixed remainder可后续编辑/清理，all-mistake记录同tx墓碑+delete。archive仍永久保护原snapshot和固定target键，旧recordId不复活，student owner不改。关闭仅拒绝新consume，历史GET/同canonicalPUT、guards与pins永远有效；不能清receipt/pin或部署guardless旧binary。

灾难恢复停写、完整pg_dump→自有隔离restore，核对所有receipt/snapshot/原ID/payload/result、当前/fingerprint/tombstone和全部函数/trigger/FK；保留同对象桶。prepared/sending/conflict/complete消费者状态也一并恢复；原receipt提交而current已修改/删除时仅历史GET完成旧op，零再消费。unknown commit先同payload历史查询，不Delete/Copy补偿。非空receiptDown拒绝，回退采用仍具guards的新binary停处理或完整已核验备份恢复。测试输入沿上述snapshot专项变量，真实S3联合验证见SourceHandoff。

## 自由复习升级与回退

自由复习可产生NULL plan_id的已发题，旧Student二进制不能安全读取。维护窗口先停止旧Student写方、完整备份学习数据，应用FreeReview迁移并升级全部Student实例，确认新schema/CHECK与新端点正常后，才允许后续Portal入口启用；不支持新旧Student混跑。保持Student/Lexarbor内网边界，Portal仍负责账户→学生授权，不向浏览器暴露内部路由。

停入口时保留新Student/schema/既有题和真实作答/评分历史。普通旧binary回退与无条件Down不安全；仅无NULL题且全部写方停机/已备份时受控Down恢复NOT NULL。有NULL时Down固定失败，不删除记录换取回退；恢复旧部署需另行维护与已核验备份。结构及测试见 [迁移](../database/migrations.md#自由复习迁移与回退)、[FreeReview](../modules/VocabularyLearning/FreeReview.md)。

## 填字母存储升级与回退

FillLetters reviews need no activation; since ADR-0028 Lexarbor decides when a review is FillLetters (see
[On-demand learning questions](#on-demand-learning-questions)). There is no post-upgrade activation step or
replacement disable switch. The removed
`VocabularyLearning:FillLettersEnabled` key, including a leftover false environment value, is ignored.
`VocabularyLearning:FillLettersSlowAnswerMs` remains an independent positive threshold (default 15000 ms).

`Host/Program.cs` resolves validated learning options and then calls the Student
`DatabaseInitializer.InitializeAsync`. The shared initializer applies pending EF migrations and
repairs legacy/stamped missing tables; Student converges `VocabularyFillLettersSchema.Sql` under
its existing startup session lock and transaction. This applies `AddVocabularyFillLetters` and
its nullable choice columns automatically without a feature flag. A failed startup is not a
completed upgrade.

Keep review traffic stopped through the maintenance window. Stop old Student writers and back up
the complete Student database. Deploy compatible User/Teacher backends and User UI before
restoring review traffic, upgrade all Student instances, and verify successful startup migration,
NULL-safe reads and the mutually exclusive answer-shape CHECK before resuming learning. Existing
merged consumers support direction 3; old Student binaries cannot safely read it, and mixed
old/new writers are unsupported. No switch-on is needed. Actual all-instance deployment and
physical-phone acceptance remain on [IKMCXG](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKMCXG).
Configuration and implementation are described in [DailyLearning](../modules/VocabularyLearning/DailyLearning.md).

Saved pending questions reuse their persisted pattern and remain judgeable, with audio unlocked
only by the saved answer; statistics retain all saved results. Repeated initialization preserves
answered and expired direction-3 history. Emergency suspension uses existing review traffic or
service controls while retaining compatible Student/schema/history; do not add a feature-disable
option or delete data. A previously deployed FillLetters-capable version is a possible compatible
application rollback, subject to its other contracts; an arbitrary pre-FillLetters binary is not.
The complete semantic boundary is in [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md#填字母题型).

When direction-3 rows exist, Down fails under the exclusive lock and preserves questions,
attempts, columns and migration history. Only with no direction-3 rows, all writers stopped and
a verified complete backup may a controlled Down remove this migration's columns/CHECK and
restore NOT NULL choice fields. Other migration boundaries, including free review, still apply.
Recovery must retain direction-3-capable readers/judgers or restore a verified complete backup
during maintenance. See [migrations](../database/migrations.md#填字母存储迁移与回退) for schema and tests.

## On-demand learning questions

Since [ADR-0028](../../../../../docs/adr/0028-lexarbor-selects-learning-question-types.md), Student gets every new
learning question from Lexarbor's `POST /api/vocabulary/learning-question`. Student gets new questions
only after a notebook submission is approved (ADR-0027). See [Lexarbor business API keys](#lexarbor-business-api-keys)
for compatible builds and authentication. A missing route or rejected credential gives 503
`VOCAB_CATALOG_UNAVAILABLE`. Saved questions stay answerable.

Before routing review to Lexarbor [#408](https://github.com/philfanzhou/Lexarbor/pull/408)
(first revision `3a2ba67`), upgrade the User Portal BFF and frontend, the Teacher
Portal statistics consumers and all Student instances. Student startup applies
`20261114000000_AddVocabularyPartOfSpeechChoice`, which keeps older question
snapshots readable. Lexarbor can return the type on any catalog review request.
After direction 7 has been issued, keep compatible Student and Portal readers
when rolling back the provider. The Student migration refuses downgrade while
any direction 7 snapshot exists, including answered and expired questions.

### Linked word-family review

Deploy the Lexarbor meaning-pair update before the corresponding Student build.
Student startup applies `20261116020000_AddVocabularyFamilyMeaningPair`. Existing
Notebook provenance stays readable in the database. Linked review uses saved
meaning pairs, and old links use ordinary review until a pair is saved. Rolling
back this migration preserves the Notebook and removes its saved pair IDs.

Deploy compatible Student and both Portal builds before enabling linked review traffic. Student startup applies `20261115010000_AddVocabularyLinkedReview`, adding nullable question clues and extending the Notebook relationship check. Old question and Notebook rows keep their existing values. Lexarbor [#406](https://github.com/philfanzhou/Lexarbor/pull/406), first available at `650ab65`, supports the optional review relationship. An earlier provider with the catalog route can still produce ordinary reviews. For Lexarbor #408, follow the client-first order above.

After issuing a linked question or saving an inflected Notebook source, use linked-review-capable Student and Portal builds with the retained database, including if the provider is rolled back. Down refuses to drop the new fields or restore the old check while any direction 4–6 question, question source hint or inflected Notebook source exists.

Verify with a test student's derived or inflected word in daily and free review. Run `VocabularyLinkedReviewPostgresTests` against dedicated PostgreSQL and perform the [mobile browser checks](../../../../../tests/frontend/README.md#word-family-notebook).

## 持续计划升级

`AddVocabularyContinuousPlans`（[迁移说明](../database/migrations.md#持续计划迁移与回退)）沿用填字母的升级顺序
（[ADR-0019「持续计划」](../../../../../docs/adr/0019-vocabulary-learning-context.md#持续计划)）：停止旧写方与学习流量，
完整备份 Student 数据库，升级全部 Student 实例并确认启动迁移成功，再部署兼容的 Teacher/User Portal 后端与前端，最后恢复流量。
旧 Student 二进制不能与多书段范围混跑。迁移在第一次启动时一次性恢复符合条件的历史 Completed 计划；之后的重复启动
只收敛结构。未升级的 Portal 读取计划时 `bookId`/`unitIds` 返回第一个书段，不会报错，但看不到追加的书。

## 每日两组任务升级

本次只给 `vocab_plan_day` 增加可空 text 列 `daily_tasks`，没有删表、重建记忆卡、重置计划或批量改写学习记录。升级分为结构扩展和业务切换两步；生产执行前必须在实际数据库上完成下面的只读检查和备份。仓库中的受控演练不代表生产已迁移。

### 迁移前检查

在实际 Student 数据库执行并保存结果；以下查询只读。最后三天按存储的学生本地日期分组，不能把数据库服务器日期当作所有学生的今天。

```sql
BEGIN TRANSACTION READ ONLY;
SET LOCAL statement_timeout = '30s';
SELECT current_database(), current_setting('server_version');
SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId" DESC LIMIT 3;
SELECT column_name, data_type, is_nullable, column_default
FROM information_schema.columns
WHERE table_schema = current_schema() AND table_name = 'vocab_plan_day' AND column_name = 'daily_tasks';
SELECT pg_size_pretty(pg_total_relation_size('vocab_plan_day')) AS plan_day_size;
SELECT local_date, count(*) AS days,
       count(*) FILTER (WHERE completed_at IS NOT NULL) AS checked_in,
       count(*) FILTER (WHERE completed_at IS NULL) AS unfinished,
       sum(new_words_learned) AS recorded_new_words
FROM vocab_plan_day WHERE local_date >= CURRENT_DATE - 2
GROUP BY local_date ORDER BY local_date;
SELECT 'plan_days' AS fact, count(*) FROM vocab_plan_day
UNION ALL SELECT 'checked_in_days', count(*) FROM vocab_plan_day WHERE completed_at IS NOT NULL
UNION ALL SELECT 'cards', count(*) FROM vocab_memory_card
UNION ALL SELECT 'attempts', count(*) FROM vocab_attempt
UNION ALL SELECT 'review_logs', count(*) FROM vocab_review_log;
COMMIT;
```

升级前允许没有该列；已有列必须是可空 text。实际旧库缺少此前迁移、列形态异常或查询失败时先定位差异，不手工盖迁移章、不清空历史继续。结构变更只追加可空列、不带默认值；取得短暂表锁后完成，不做全表数据回填。DDL 设置5秒锁等待上限；被长事务阻挡时迁移失败且不盖成功章，解除阻挡后重试，不长期堵住请求。已有启动锁仍负责多个新实例之间的迁移串行化。

### 备份与切换顺序

1. 预先准备兼容 Student 镜像与 User Portal BFF、前端。进入低峰维护窗口，暂停学生、教师和内部调用方对 `/api/vocabulary` 的访问并等待在途请求结束；`today` 也会写计划日，不能仅停 answer。停止全部旧 Student 写方及其自动重启，避免新旧规则混跑。
2. 在停止写入后备份完整 Student 数据库，保留已部署镜像与配置版本；将备份恢复到隔离库并核对迁移历史、计划日、卡、题目、作答与评分日志。保留迁移前对账结果。只生成备份文件或查看目录不算验证恢复成功。
3. 启动新 Student，自动执行 [AddVocabularyDailyTasks](../../src/Database/Migrations/20261026000000_AddVocabularyDailyTasks.cs) 并收敛列。确认所有实例启动成功、迁移历史已登记，再部署兼容 User Portal BFF 与前端。BFF today 原样转发 learning，Teacher Portal/Homework 继续消费真实进度与打卡结果。
4. 在学习流量尚未恢复时重新运行对账查询：加列本身不改变任何旧行，已打卡日、卡、作答和评分日志数量应保持。确认新前端正确显示两组与补位进度后恢复访问。客户端刷新今日任务；旧未答题保留可判分，只复用属于当前计划且入选当天名单的待答题。
5. 观察首批当天任务转换。已打卡日不重算；未打卡日延续已学新词数量和真实已复习集合，已复习词优先计入独立复习组及补位组，超过新上限的已做记录也保留。两个组均已满足时可直接完成打卡，不要求重做、不重放历史 Attempt 或 FSRS 评分。当天修改范围或数量从次日每日任务生效。

可提前做纯加列扩展：旧服务在尚无新名单时可继续使用原字段。列存在本身不启用新规则，也不需要伪造 EF 迁移历史；最终由新 Student 正常登记迁移。切换业务时仍按上述顺序暂停写入。若词库暂时不可用，旧题仍可判分，旧日进度按原记录保存，延迟名单转换；词库恢复后再转换，不能把半份或空名单永久保存为新规则。

### 回退边界

仅完成加列、尚未保存新名单时，可保留新增列并恢复旧应用；没有必要删除列。启用新规则并保存名单后，保留能读写新名单的服务/schema，暂停学习并修复或发布兼容版本，不能直接恢复旧 Student 写方。Down 在存在任一新名单时拒绝并保全数据。

恢复升级前备份会舍弃升级后的学习记录，不能宣称无损回退；确需恢复时先停止写入、完整保存升级后的数据库并核对增量，明确处理这些记录后再执行。不得删除名单、作答或记忆卡来绕过回退保护。

验证入口：`VocabularyDailyTasksPostgresTests` 覆盖真实旧版本升级、当天部分/超额复习进度承接、表锁超时后的重试、完整备份恢复和重复初始化；`VocabularyLearningServiceTests` 覆盖词库故障后延迟转换，完整链发现/幂等和结构收敛分别由 `MigrationDiscoveryPostgresTests` 与 `VocabularyDailyMigrationPostgresTests` 验证。需专用 PG15 与自有容器的 `STUDENT_SCAN_TEST_CONNECTION` / `STUDENT_SNAPSHOT_TEST_PG_CONTAINER`。

继续学习的有限批次复用 daily_tasks JSON，无额外数据库迁移。旧JSON字段缺省保持可读；旧打卡、新词累计和记忆卡不重置，旧无限加学记录不改造为虚构批次。旧版本不能维护批次停止与进度，因此恢复学习前需一起升级Student、User Portal BFF和前端。历史跨日期/计划/书籍的同键卡始终参与新词排除；旧打卡历史不因本批完成再记一次。验证入口包含 `VocabularyLearningServiceTests.Extra.cs` 与 `VocabularyDailyTasksPostgresTests` 的跨日、并发、有限批次和历史数据保留场景。

## Continuous daily vocabulary upgrade

Follow [ADR-0024](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md). Existing ids, cards, attempts, review logs, saved daily assignments and completedAt are retained. No database columns are dropped or added. Empty segments with an empty legacy book id is the new review-only representation. Upgrade Student and Homework, then both BFFs and frontends before restoring vocabulary traffic; the new Homework query/creation behavior is required to hide historical vocabulary assignments. Once empty-scope settings exist, do not roll back to an old binary that requires a book; forward-fix or restore a complete pre-upgrade backup while writes are stopped. Tests use dedicated disposable PostgreSQL databases and verify repeat-startup history preservation.

## Required vocabulary scope upgrade

Follow [ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md). No tables or columns change. Before upgrading, count the affected settings with the read-only query in the ADR. Deploy Student first: migration `20261030000000_EndReviewOnlyVocabularyPlans` ends every Active setting with an empty scope and writes one `end` change; `DatabaseInitializer` re-runs the same idempotent SQL on each startup. Cards, attempts, review logs, saved daily lists and check-ins are retained. Then deploy both BFFs and both frontends; until then, older pages that submit review-only receive 400. Rolling back binaries needs no database change, but the older Student recreates review-only defaults on the next visit and a later upgrade ends them again; Down does not reactivate ended settings. Verify with the Student Release tests against a dedicated PostgreSQL (`VocabularyDailyTasksPostgresTests`, `MigrationDiscoveryPostgresTests`).

## Legacy listening calendar compatibility

The Student-only update adds [AddLegacyListeningCalendar](../../src/Database/Migrations/20261028000000_AddLegacyListeningCalendar.cs); Portal and browser contracts stay compatible. Stop all Student writers during the schema change, back up the complete database and verify restoration into an isolated database before switching. Let the upgraded Student run the migration/startup convergence, then verify the mirror trigger, unique source reference, backfilled post-activation count/totals and unchanged original sessions, native passes and activation instant. Resume traffic and confirm an old-interface report contributes once to the same student/teacher calendar. Existing qualifying records are included without requiring replay or browser refresh.

Legacy compatibility retains elapsed time and the original visit/session effectiveness; it cannot reconstruct speed, individual loops or coverage. See [ListeningCalendar](../modules/ListeningCalendar.md#storage-and-migration). Keep the compatibility schema and code when repairing an upgrade. Down refuses if compatibility rows exist; use a forward fix or a verified full restore with writers stopped and post-backup learning accounted for. Do not delete learning records to force downgrade. Verify locally with the Student Release build/tests and a dedicated PostgreSQL connection; the focused suite is `TextbookListeningPostgresTests` (including `LegacyListeningCalendarPostgresTests.cs`).

## Lexarbor business API keys

Use a Lexarbor build containing [#403](https://github.com/philfanzhou/Lexarbor/pull/403)
(first compatible revision `2d66fef`) and pin its image using `LEXARBOR_IMAGE`.
Follow the [provider's upgrade steps](https://github.com/philfanzhou/Lexarbor/blob/2d66fef/docs/development/Deployment.md#business-api-key-upgrade)
in a maintenance window. Record the previous submission JWT subject before upgrading.
Issue a `catalog` key for Student and, when notebook integration is used, a separate
`meaning-submissions` key whose caller ID is that exact subject (default `ruoyu.student`).
Keep the existing supplementary book and submission IDs.

Set the following in a deployment-owned mode-0600 environment file outside the
repository and export its absolute path as `STUDENT_LEXARBOR_ENV_FILE` for
`start.sh` and the test deployment script. Example variable names:

```dotenv
Lexarbor__BaseUrl=https://lexarbor.internal
Lexarbor__ApiKey=<catalog-key>
Lexarbor__Integration__ApiKey=<meaning-submissions-key>
```

Omit the last line for deployments without notebook search and submissions.
Both scripts validate the file before stopping containers.
Use HTTPS for the keys. An isolated test network can set
`Lexarbor__AllowInsecureHttp=true` explicitly for internal HTTP. Student uses
dedicated clients, disables redirects and redacts request headers in HTTP client logs.
Each supplied key takes precedence over the previous authentication mode for its route.
Missing or rejected catalog credentials on the upgraded provider return the existing
catalog or audio unavailable error. Missing or rejected integration credentials leave
local notebook reads available but prevent search, submission and status updates.

With keys unset, Student can still call pre-#403 Lexarbor using anonymous
catalog reads. The optional legacy integration uses
`Lexarbor:Integration:Enabled=true`, the previous `Issuer`, `Audience`,
`Subject`, `KeyId` and `PrivateKeyPath` values, and the matching provider public
key. Its HTTPS rule uses the legacy `Lexarbor:Integration:AllowInsecureHttp`
setting. During migration, preserve the old deployment configuration for rollback.
Once verified, retire old signing configuration and public rate-limit overrides.
Check books, question generation, pronunciation and, when enabled, search and
lookup of an existing submission before resuming vocabulary traffic. To rotate a
key, issue its replacement with the same caller ID and scope, restart Student
with the replacement, verify calls, then revoke the old key. A rollback to a
pre-key provider restores the former configuration on both services. No Student
database migration is required.

## Photo import

[Notebook photo import](../modules/VocabularyLearning/Notebook.md#photo-import) is off by default. Enabling it requires the following configuration.

1. StructaDoc v0.1.14-rc.1 or later, `Recognition:Enabled` and an enabled default MinerU Cloud Provider. The photo is sent to MinerU Cloud through StructaDoc.
2. A dedicated StructaDoc API client for Student with the `image:recognize` scope.
3. Lexarbor v0.1.12-rc.3 or later with the batch meaning lookup route, a Student `catalog` key for preview, and the `meaning-submissions` key for submitting definitions at confirmation. See [Lexarbor business API keys](#lexarbor-business-api-keys).

| `start.sh` variable | Setting |
|---|---|
| `VOCAB_PHOTO_IMPORT_ENABLED=true` | `VocabularyPhotoImport:Enabled` |
| `VOCAB_PHOTO_IMPORT_STRUCTADOC_URL` | `VocabularyPhotoImport:BaseUrl`, the HTTP(S) StructaDoc root |
| `VOCAB_PHOTO_IMPORT_STRUCTADOC_KEY` | `VocabularyPhotoImport:ApiKey` |

With `Enabled=true`, an invalid StructaDoc URL or missing key stops Student at startup. `VocabularyPhotoImport:RecognitionBudgetSeconds` defaults to 150 seconds and `VocabularyPhotoImport:MaxResponseBytes` defaults to 4 MiB. Each Lexarbor batch uses the catalog client's five-second timeout. The portals allow up to 300 seconds for a preview. Set `VOCAB_PHOTO_IMPORT_ENABLED=false` and restart Student to disable the feature.

For a smoke test, upload a printed list from a test notebook with a single-meaning word, a multiple-meaning word, and an unlisted word with parallel translations in one entry. Verify the preselected meaning, the explicit selection and the complete editable printed definition. The Student outbound calls should show StructaDoc recognition and Lexarbor batch lookup.

## Word-family notebook

Deploy Lexarbor with the [family lookup routes](https://github.com/philfanzhou/Lexarbor/blob/3a2ba67/docs/api/VocabularyFamilies.md) and configure Student's `catalog` API key. If upgrading to a provider that produces part-of-speech questions, follow the client-first order above. Enable the new Notebook entry by deploying compatible Student and Portal builds.

Student startup adds the family columns and source table. `AddVocabularyNotebookSources` automatically backfills legacy sources and removes the former family-only spelling index. Old entries have a null source and manual priority. Once any source has been recorded, the migration rejects Down so the stored links are retained. Verify family candidates and select a meaning on a test student after the catalog, Student and Portals have been upgraded.


### Multiple-source rollout

Back up the complete Student database before upgrading. Stop older Student writers
and start the new Student build; its migration and startup convergence perform the
backfill automatically. Deploy compatible User and Teacher Portal frontends to
allow same-spelling selections and display every saved source. No Lexarbor API
change is required: each review still requests one confirmed relation at its exact
target. Catalog corrections remain Lexarbor's responsibility and must not be
inferred or applied as part of the learner-data migration.

Keep the compatible Student version and schema after sources are stored. The old
application represents only one source and cannot preserve multi-source semantics;
Down refuses rather than discard provenance. Check that legacy source counts match
the backfilled rows, existing learner data is unchanged, repeat startup is idempotent,
and both `eased` forms can be selected together. Run the PostgreSQL source tests and
[mobile browser checks](../../../../../tests/frontend/README.md#word-family-notebook).

For the learning key, historical backup import, per-student cutover and rollback, see [Vocabulary learning handoff](LearningHandoff.md).
