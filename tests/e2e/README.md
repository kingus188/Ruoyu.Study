# Cross-service E2E verification

| Case | What it verifies |
|------|------------------|
| `04-admin-bind-student.py` | The User Portal console binds an account and the student login returns that relationship. |
| `05-textbook-audio.py` | An owned recording imported into Doctheca plays through the User Portal relay. |
| `06-worksheet-review.py` | A two-page worksheet is extracted, reviewed by the teacher, corrected by the learner and read back after a new login. |

The managed-source Worker cases were retired with the in-repository Mistake service. Their intake, handoff and return APIs are disabled in the deployed Emenda Standalone mode. Provider verification lives with Emenda and Portal consumer verification lives in the shared BFF suites. See [ADR-0031](../../docs/adr/0031-retire-mistake-to-emenda.md) and the [integration test guide](../integration/docs/README.md).

Run local transport and fixture tests with:

```bash
python3 -m unittest tests.e2e.test_admin_session tests.e2e.test_textbook_audio
```

## 可选管理端 case04

case04 通过 User Portal 管理端（[ADR-0030](../../docs/adr/0030-portal-hosted-administration.md)，替代已停用的 Ruoyu.Admin）创建学生并绑定账号。仅主动选择 case04 时才需要管理端的服务端会话，并准备当前无绑定学生的测试账号；case 不代删既有绑定。其他 case 不需要 `E2E_CONSOLE_*`。

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_STUDENT_PHONE='专用未绑定账号手机号'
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

transport（`lib/admin_session.py`）只访问 `/api/console/*`，会话与 CSRF 只用 `/api/console/auth/session` 和 `/api/console/auth/csrf`（`X-SignaCore-CSRF` 头与 `UserPortal.ConsoleCsrf` Cookie），不调用登录、登出等其他 auth 路由；同源 Cookie/CSRF、正常 CA/TLS、单次写、重定向拒绝、失败废弃会话等保证保持；仅数字 loopback 本机 HTTP 用于自动回归。401/403 时重新登录后显式重跑，不自动 refresh 或 Bearer 降级。Set `E2E_INCLUDE_ADMIN_CASE=true` to include case04 in the repository verification runner.case04 仅清理其确切自有学生（`DELETE /api/console/students/{id}`），清理失败不会抹掉原失败。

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
Select this case explicitly. The standard-library safety checks
are `python3 -m unittest tests.e2e.test_textbook_audio`; they do not establish real
deployment or physical-device acceptance.

## 两页作业 case06

在测试机或能访问两个测试门户的环境中运行。使用 Python 3、`requests` 和 Pillow。将
`E2E_USER_URL` 和 `E2E_TEACHER_URL` 指向对应的门户（HTTPS，或在测试机使用回环 HTTP），
`E2E_WORKSHEET_ACCOUNTS_FILE` 指向当前用户持有、仅其可读的专用测试账号 JSON 绝对路径。
脚本读取现有验收账号格式中的 `student.studentId`、`accounts.student.{username,secret}` 和
`accounts.teacher.{username,secret}`。教师须能审核该测试学生的数学题。

```bash
bash tests/e2e/run.sh 06-worksheet-review.py
```

本用例通过真实门户 API 写入[合成作业](fixtures/worksheet-review/README.md)。学生阶段通过后才进入教师阶段；
任一阶段失败都会停止并返回非零。中断后用同一账号、同一份样本串行重跑，会复用原任务并回读已写的订正记录。
结果留在该测试学生名下。这个入口验证门户 API，页面切回的行为由前端测试覆盖。
