# 跨服务 E2E 验证

01–03 验证上传、后台处理和审核后的持久结果，使用调用测试的程序准备的学生、教师关系和签名身份；无需共享 HTTPS 登录环境、手机、密码、浏览器会话或管理端会话。脚本使用现有服务接口，不创建认证服务、不签发任意令牌、不改变学生绑定和教师科目。调用者须预建自有学生和科目 1 的教师授权，目标服务负责验证身份。

| Case | 核对的结果 |
|------|------------|
| `01-upload-worker-approve.py` | 一图入库、原图与选定目标的完整字节、审核通过、本次来源的持久交接和 Student 历史回执 |
| `02-upload-worker-reject.py` | 本次 item/operation 的持久退回、确切返回记录与原载荷摘要、退回图片字节和永久历史 |
| `03-multi-image-review.py` | 三张图片的完整有序来源、每张目标与字节、单项审核和原交接回执 |
| `04-admin-bind-student.py` | 可选部署抽查：无学生账号经 User Portal 管理端（ADR-0030）绑定后，User Portal 看到关系 |

业务规则只引用 [SourceIntake](../../src/services/ruoyu.mistake/docs/modules/SourceIntake.md)、[SourceTargets](../../src/services/ruoyu.mistake/docs/modules/SourceTargets.md)、[SourceReturns](../../src/services/ruoyu.mistake/docs/modules/SourceReturns.md)、[SourceHandoffs](../../src/services/ruoyu.mistake/docs/modules/SourceHandoffs.md) 和 [Student 原退回摘要](../../src/services/ruoyu.student/docs/Integration/Mistake/ReturnedReceipt.md)。原 `uploads/` 来源与选定目标是分别保留的图片；默认列表隐藏已退回历史，不证明物理删除。任意旧 `status=5`、当前记录 404、HTTP 200 或路径前缀都不代表本次操作完成。

## 无外部环境的代码验证

```bash
python3 -m unittest tests.e2e.test_worker tests.e2e.test_admin_session
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

Worker 回归用标准库启动随机 loopback HTTP，实际执行三个 case 入口及客户端；覆盖准确关联、失败、未完成、安全输入和零破坏性清理。它只证明脚本正确处理响应。真实 PostgreSQL、Seaweed/S3、Student HTTPS/RS256 的联合验证仍由既有 `SourceTargetS3Tests`、`SourceReturnS3Tests`、`SourceHandoffS3Tests` 承担，环境参数和运行入口见上述能力文档；不需要人工浏览器登录。缺环境跳过不能记为通过。

## 用受控身份运行 Worker

在仓库外创建普通非软链接文件，权限 `0600` 或更严格，最多 32 KiB。版本和字段必须精确匹配，禁止重复 JSON 键、未知字段和控制字符。示例中的身份和 token 都是占位，不能直接运行：

```json
{
  "version": 1,
  "origins": {
    "user": "https://user.test",
    "teacher": "https://teacher.test",
    "student": "https://student.test",
    "mistake": "https://mistake.test"
  },
  "identity": {
    "studentId": "11111111-1111-4111-8111-111111111111",
    "studentAccountId": "owned-student-account",
    "teacherAccountId": "owned-teacher-account"
  },
  "tokens": {
    "user": "replace-with-trusted-user-token",
    "teacher": "replace-with-trusted-teacher-token",
    "admin": "replace-with-trusted-admin-token",
    "snapshot": "replace-with-student-uploads.snapshot-service-token",
    "handoff": "replace-with-student-uploads.handoff-service-token",
    "return": "replace-with-student-uploads.return-service-token"
  }
}
```

学生绑定通过真实 Student 查询核对，教师权限通过真实 Teacher BFF 读取与审核核对；解析 JWT 内容不授予权限。普通 User、Teacher、Admin token 与 Student 专用服务 token 分开。专用 token 沿已有 60 秒寿命/受信 RS256 合同，由调用者在文件中及时更新；每次请求重读受限文件，origins 和身份运行中不得变化。客户端不自动登录、刷新、匿名重试或重发写。

```bash
export E2E_WORKER_IDENTITY_FILE=/outside-repository/worker-identity.json
# 私有 CA 可选，保留系统根并正常验证 SAN
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt
bash tests/e2e/run.sh                 # 默认仅 01–03
python3 tests/e2e/cases/02-upload-worker-reject.py
```

这些地址属于调用者自有实例。携带真实 token 的请求使用正常 HTTPS；本机自动测试允许数字 loopback HTTP。无需部署到共享机器。脚本不构建、启停容器、安装全局 CA 或清空数据库。可用 `E2E_FIXTURE_DIR` 指定图片目录；`E2E_HTTP_TIMEOUT`、`E2E_MISTAKE_TIMEOUT`、`E2E_POLL_INTERVAL` 调整超时和轮询间隔。签名图片 URL 只在内存使用，图片 GET 不携带 Bearer/Cookie，拒绝重定向，输出不包含响应原文或凭据。

退回审核只发送一次，202 或已接受的待处理结果继续读取同一个持久 operation。成功必须同时核对 Completed 和 Student 原 receipt。返回记录若已经被后续处理删除、客户端尚未观察到原图片载荷，则明确报告 `return_payload_not_observed`；不拿 receipt 的自报摘要代替独立核验，更不重建已消费记录。历史交接可在当前来源删除后查询，原 snapshot 与图片仍须可读。

Worker case 保留精确自有上传 ID、原历史和返回记录，输出 `RETAINED`。Worker 可以在查询和删除之间取得来源，客户端没有原子证明可删的接口，所以失败时也不尝试 DELETE/reset-status，不枚举差集或猜 ID。需要结束实验时，由调用者移除整个自有临时环境；不要删除共享历史。

## 可选管理端 case04

case04 通过 User Portal 管理端（[ADR-0030](../../docs/adr/0030-portal-hosted-administration.md)，替代将要停用的 Ruoyu.Admin）创建学生并绑定账号。仅主动选择 case04 时才需要管理端的服务端会话，并准备当前无绑定学生的测试账号；case 不代删既有绑定。其他 case 不需要 `E2E_CONSOLE_*`。

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_STUDENT_PHONE='专用未绑定账号手机号'
export E2E_TEACHER_PHONE='测试教师手机号'
bash tests/e2e/run.sh 04-admin-bind-student.py
```

管理端 transport 只接受 HTTPS origin（数字 loopback 除外），因此 case04 需要 User Web 前的 HTTPS 入口：该入口转发 `X-Forwarded-Proto: https`，管理端回调也注册在这个 HTTPS origin 下。`E2E_CONSOLE_URL` 与 User Portal API 共用 User Web 的公网 origin，所以 `E2E_USER_URL` 必须是另一个 origin（默认 `:5003` 即可）：与管理端同 origin 的请求都走管理端 transport。

在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录后，从该精确 origin 的浏览器 Cookies 读取 `UserPortal.ConsoleSession`，只在仓库外 0600 普通文件保存以下材料；无需导出访问令牌、密码或 appsecret：

```json
{
  "version": 2,
  "consoleOrigin": "https://<user-web-tls-origin>",
  "cookies": { "consoleSession": "replace-with-current-session-cookie" }
}
```

transport（`lib/admin_session.py`）只访问 `/api/console/*`，会话与 CSRF 只用 `/api/console/auth/session` 和 `/api/console/auth/csrf`（`X-SignaCore-CSRF` 头与 `UserPortal.ConsoleCsrf` Cookie），不调用登录、登出等其他 auth 路由；同源 Cookie/CSRF、正常 CA/TLS、单次写、重定向拒绝、失败废弃会话等保证保持；仅数字 loopback 本机 HTTP 用于自动回归。401/403 时重新登录后显式重跑，不自动 refresh 或 Bearer 降级。可通过 `E2E_INCLUDE_ADMIN_CASE=true` 显式把 case04 加到默认批次；这项部署抽查不是本仓库代码验收前置。case04 仅清理其确切自有学生（`DELETE /api/console/students/{id}`），清理失败不会抹掉原失败。

## Real textbook audio case05

`bash tests/e2e/run.sh 05-textbook-audio.py` explicitly exercises a genuine owned
SignaCore/Doctheca/Student/User Portal deployment ([ADR-0021](../../docs/adr/0021-textbook-audio-from-doctheca.md)).
It imports three owned MP3 recordings through the actual Doctheca administrator API
into an operator-owned parsed document, links them to two structure nodes, then
plays them through the 听课文 module and the same-origin User Portal relay. It
requires exact pinned component identities, synthetic real logins/two linked
students, legal MP3 bytes, normal browser CA trust and the separately opted-in
exact-resource storage fault helper. Inputs, upgrade order, proxy/logging/limits,
fault ownership, real expiry, evidence scopes and recovery are documented in
[Textbook audio deployment acceptance](../../docs/deploy-test/TextbookAudio.md).
It is excluded from the default Worker batch. The standard-library safety checks
are `python3 -m unittest tests.e2e.test_textbook_audio`; they do not establish real
deployment or physical-device acceptance.
