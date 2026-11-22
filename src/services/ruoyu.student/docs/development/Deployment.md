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

## Legacy listening calendar compatibility

The Student-only update adds [AddLegacyListeningCalendar](../../src/Database/Migrations/20261028000000_AddLegacyListeningCalendar.cs); Portal and browser contracts stay compatible. Stop all Student writers during the schema change, back up the complete database and verify restoration into an isolated database before switching. Let the upgraded Student run the migration/startup convergence, then verify the mirror trigger, unique source reference, backfilled post-activation count/totals and unchanged original sessions, native passes and activation instant. Resume traffic and confirm an old-interface report contributes once to the same student/teacher calendar. Existing qualifying records are included without requiring replay or browser refresh.

Legacy compatibility retains elapsed time and the original visit/session effectiveness; it cannot reconstruct speed, individual loops or coverage. See [ListeningCalendar](../modules/ListeningCalendar.md#storage-and-migration). Keep the compatibility schema and code when repairing an upgrade. Down refuses if compatibility rows exist; use a forward fix or a verified full restore with writers stopped and post-backup learning accounted for. Do not delete learning records to force downgrade. Verify locally with the Student Release build/tests and a dedicated PostgreSQL connection; the focused suite is `TextbookListeningPostgresTests` (including `LegacyListeningCalendarPostgresTests.cs`).

## Lexarbor business API keys

Use Lexarbor v0.2.0-rc.5 or a compatible version. Student forwards learner requests under `/learning/v1/api/vocabulary` and preserves the Portal HTTP contract. Student owns student identity, first-access provisioning and the durable deletion outbox.

Single-unit practice requires a Lexarbor build containing [the unit practice endpoints](https://github.com/philfanzhou/Lexarbor/blob/560d1329f1a6d78bbe68166da0e936493b321a78/src/Lexarbor.Service/Learning/UnitPracticeEndpoints.cs). The v0.2.0-rc.5 tag predates those routes. The choice and mixed question modes also require [Lexarbor PR #440](https://github.com/philfanzhou/Lexarbor/pull/440), merged as `59c954fd`, which migrates Lexarbor's learner schema to version 4. Upgrade Lexarbor before the User Portal: an older Lexarbor ignores the mode and starts a spelling session, which the portal rejects as an unexpected response. Student forwards the new request fields unchanged. Lexarbor's learning service also needs its own catalog origin and catalog-scoped key to create the practice snapshot. Saving a missed word uses Lexarbor's existing meaning-submissions key (`Lexarbor:Integration:ApiKey`) to resolve the word and meaning. A successful book lookup through Student only verifies Student's catalog configuration. The [live mobile integration check](../../../../../tests/integration/docs/README.md#single-unit-practice) exercises both reads, grading and correction.

For the unit practice book picker, deploy Lexarbor with `GET /api/vocabulary-books/unit-practice` first, then Student and the User Portal.

| Student setting | Purpose |
|---|---|
| `Lexarbor:BaseUrl` | Internal HTTPS Lexarbor origin. An explicitly configured trusted HTTP test origin requires `Lexarbor:AllowInsecureHttp=true`. |
| `Lexarbor:Learning:ApiKey` | Server-side key with the learning scope for a stable caller. |
| `Lexarbor:Learning:StoreId` | On a new installation, pin the UUID from authenticated `GET /learning/v1/storage` for a fresh caller store. A migrated installation uses its saved store and generation. |
| `Lexarbor:ApiKey` and `Lexarbor:SupplementaryBookId` | Catalog key and supplementary-book filter for book and unit browsing. |
| `Lexarbor:Integration:ApiKey` | Meaning-submissions key for manual notebook search. |

Keep keys in the Student secret environment file. Lexarbor manages FSRS, grading, question generation, notebook submissions and photo recognition, including its own provider credentials. After changing Student settings, verify the student and teacher Portal views and use a synthetic learner for write and retry checks.

An unbound installation returns 503 for learning. An installation with old learning tables must first complete the [verified handoff and table retirement](LearningHandoff.md) on Student `7ae1659d`. Startup preserves any remaining local history and stops with the upgrade instruction.
