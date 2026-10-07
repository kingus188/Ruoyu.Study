# 生产同构测试环境 E2E

这组测试只访问已经运行的生产同构测试环境（当前为 `192.168.55.10`）。它不负责构建镜像、启动容器、停止容器、清空数据库，也不创建 Docker 网络。

## Case 取舍

| Case | 处理 | 原因 |
|------|------|------|
| `01-upload-worker-approve.py` | 保留 | 覆盖真实登录、User → Student → Mistake Worker → OSS、Teacher 审核通过和状态收敛 |
| `02-upload-worker-reject.py` | 保留 | 覆盖 Worker 产出、教师退回、OSS 回迁、错题删除和退回上传记录 |
| `03-multi-image-review.py` | 保留 | 覆盖 Worker 多图分组、`sourceRegions` 序列化、OSS 迁移和记录清理 |
| `04-admin-bind-student.py` | 保留 | 覆盖无学生账号经 Admin 创建并绑定学生后，User Portal 登录返回学生关系。Admin 已迁出为外部仓库（见下），本 case 跨仓库验证该契约 |
| 原 `04-multi-subject-teacher` | 删除 | 科目解析、权限过滤和 BFF 过滤已有 UT；旧 E2E 没有提供额外的跨服务断言 |
| 原 `07-doclibrary-jwks-auth` | 删除 | DocLibrary Cookie/JWKS、角色边界和错误 Token 已由认证 UT 覆盖 |

UT 仍然负责单个类、控制器、状态机和错误分支；这里仅保留需要真实 JWT、HTTP、数据库、后台 Worker 或 OSS 同时参与的链路。

当前实现由 `ruoyu.mistake` 的 `UploadPollingWorker` 处理 Student 的 Processing 上传记录；旧的 status=3 等待和 `complete-review` 聚合接口已不再作为 E2E 前置。case 会按需为测试教师临时补充 Worker 默认科目 1，并在结束时撤销这条临时授权。

## 运行

测试凭据不写入仓库。示例：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_URL=https://192.168.55.10:15444
export E2E_ADMIN_SESSION_FILE=/outside-repository/admin-session.json
# 私有测试 CA 可选；加载时仍保留系统信任根
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt
export E2E_STUDENT_PHONE='测试学生手机号'
export E2E_TEACHER_PHONE='测试教师手机号'

# 全部保留 case
bash tests/e2e/run.sh

# 单独运行一个 case
python3 tests/e2e/cases/01-upload-worker-approve.py
```

默认端口为 Admin `5020`、User `5003`、Teacher `5004`、Student `5005`、Mistake `5007`；特殊部署可用 `E2E_*_URL` 覆盖。验证码默认使用测试环境约定的 `666666`，可用 `E2E_SMS_CODE` 覆盖。

Admin Portal 已于 [ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md) 迁出为独立仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)，本仓库不再构建它，E2E 对它**没有任何代码依赖**（`lib/client.py` 全部经 HTTP 访问已部署实例）。E2E 与 Identity、StructaDoc 的处理方式一致：把它当作**已部署的外部依赖**，通过 `E2E_ADMIN_URL` 访问。镜像来自该仓库 CI 的 GHCR 官方发布：`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `ghcr.io/philfanzhou/ruoyu.admin:latest` 启动（`RUOYU_ADMIN_IMAGE` 可固定具体版本）。全部 case 都需要已部署 Admin 的合法服务端会话，使用 `admin_connect()` 检查当前 session 并取得普通 CSRF。Admin 只接受当前官方 Hosted Code+PKCE 登录后的 `adminSession`，旧管理员密码环境变量和 Bearer 不再适用。所有 Admin unsafe 写及 cleanup 同源携带 `adminCsrf` 与 `X-CSRF-TOKEN`；Portal 保持各自原有 Bearer。

**已部署 Admin 的版本前置**：会话传输要求已部署的官方镜像包含服务端会话面（Ruoyu.Admin 官方 `0.1.2` 及以后，2026-10-08 发布；2026-10-07 在 55.10 核验：`ghcr.io/philfanzhou/ruoyu.admin:0.1.2-rc.2` 仍为密码授权登录（`POST /api/auth/login`，令牌存浏览器 localStorage），无 `/api/auth/session`，对 Mistake 不携带 Authorization）。在旧版本上 `admin_connect()` 无法建立会话，夹具失败应先核对部署镜像版本再排查票据。此外 `04-admin-bind-student.py` 要求测试账号当前**无绑定学生**（首步断言 `hasStudent=false`）；账号已有学生时换用未绑定账号或由运维确认既有绑定来源后再处理，case 不代删既有绑定。

每个 case 只清理已记录的确切自有错题 ID、上传返回 ID、学生 ID 和临时教师科目；不通过枚举差集删除同账号其他新增对象。未知提交不会猜 ID 或重发原写，清理失败报告并保留原 case 失败。Worker 退回创建的关联记录没有直接返回给 caller 时不会凭差集删除，需按原生命周期后续处理。

## Admin 会话夹具与恢复

先在 `E2E_ADMIN_URL` 的正常 HTTPS 浏览器入口完成当前官方 Hosted 登录。用浏览器开发工具的 Application/Cookies 读取这个精确 origin 的 `adminSession`（HttpOnly，不能用 document.cookie 读取），在仓库外创建以下 JSON；可额外提供同源 `adminCsrf`，客户端仍从 `/api/auth/csrf` 获取匹配的 requestToken。不导出其他 Cookie、Authorization、下游 token、密码或 appsecret。

```json
{
  "version": 1,
  "adminOrigin": "https://192.168.55.10:15444",
  "cookies": { "adminSession": "替换为普通登录后当前票据" }
}
```

Linux 文件必须为普通非软链接文件，执行 `chmod 600 /outside-repository/admin-session.json`，或使用更严格权限。origin 精确匹配 scheme、host、port，URL 不含尾斜线、userinfo、basepath、query 或 fragment。使用正常 CA/SAN；仅明确数字 loopback 的本地 HTTP 允许用于 transport 回归，LAN HTTP 不受支持。夹具只读，Cookie/CSRF 缓存只在单个客户端实例内；不自动更新文件。不要把真实票据放入仓库、命令参数、聊天、日志或截图。

每个 case 检查 `/api/auth/session` 的 authenticated=true / requiresReauthentication=false，取普通 CSRF 后再运行。票据随真实登录期限、服务重启或撤销而失效；401/403 会废弃该实例的状态，须显式重新普通 Hosted 登录、导出新的受限夹具后重跑。400、坏 JSON、网络未知结果、取消和所有同源/跨源重定向都明确失败；不会自动登录、refresh、Bearer 回退或重发业务写。Admin 失败只输出固定 route family、method、status、errorKind，不输出响应 body/header 或签名 URL。

本地无需凭据的真实 HTTP 安全回归：

```bash
python3 -m unittest tests.e2e.test_admin_session
```

该回归进入 pre-commit 的非远程阶段，`--skip-e2e` 只跳已部署环境。三条 Worker case 的原业务断言仍保留；当前 source 路径/聚合删除期待与受管来源永久保留的协议差额尚待原任务处理，transport 回归通过不代表四条完整业务 E2E、旧 shared token 自然到期窗口或 strict 强制启用矩阵通过。
