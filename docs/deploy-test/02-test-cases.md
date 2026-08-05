# 联调测试用例规格

> 每个用例包含：**前置条件** / **请求** / **预期响应** / **断言** / **失败排查**。
> 这些用例由 [scripts/run-all-tests.sh](./scripts/run-all-tests.sh) 自动执行。

---

## 测试账号

| 角色 | 标识 | 凭证 | grantType |
|------|------|------|-----------|
| 管理员 | `admin` | `Qwer1234` | `password` |
| 学生 | `13800001111` | `666666` | `sms` |
| 教师 | `13800002222` | `666666` | `sms` |

> 旁路码 `666666` 由 Identity 的 `Sms__BypassCode` 环境变量配置。

---

## T1：Identity 认证冒烟

**目标**：验证 Identity 服务正常工作，能签发 JWT。

### T1a：管理员密码登录

| 项目 | 内容 |
|------|------|
| 前置 | Identity 容器 Running，端口 5002 可达，数据库已迁移 |
| 请求 | `POST http://localhost:5002/api/auth/token` |
| Headers | `Content-Type: application/json` |
| Body | `{"grantType":"password","username":"admin","password":"Qwer1234"}` |
| 预期 | HTTP 200，响应体包含 `success=true` 和非空 `accessToken` |
| 断言 | `accessToken` 长度 > 500（RSA JWT 典型长度） |
| 失败排查 | 见 [04-troubleshooting.md](./04-troubleshooting.md) "unsupported_grant_type" 和 "security_keys does not exist" |

**响应示例**：
```json
{
  "success": true,
  "message": "Login successful",
  "accessToken": "eyJhbGciOiJSUzI1NiIs...",
  "refreshToken": "...",
  "expiresIn": 86400,
  "expiresAt": 1783953768,
  "userInfo": {
    "userId": "6b874adf-8627-4c08-9340-3b44444c01fe",
    "username": "admin",
    "authMethod": "password",
    "roles": ["admin"],
    "permissions": []
  }
}
```

### T1b：学生 SMS 登录

| 项目 | 内容 |
|------|------|
| 请求 | `POST http://localhost:5002/api/auth/token` |
| Body | `{"grantType":"sms","phone":"13800001111","code":"666666"}` |
| 预期 | HTTP 200，`success=true`，`accessToken` 非空 |
| 断言 | `userInfo.roles` 包含 `student` |

### T1c：教师 SMS 登录

| 项目 | 内容 |
|------|------|
| 请求 | `POST http://localhost:5002/api/auth/token` |
| Body | `{"grantType":"sms","phone":"13800002222","code":"666666"}` |
| 预期 | HTTP 200，`success=true`，`accessToken` 非空 |
| 断言 | `userInfo.roles` 包含 `teacher` |

> ⚠️ **JSON 字段命名**：使用 **camelCase**（`grantType`），不是 OAuth2 标准的 `grant_type`。否则会返回 `unsupported_grant_type`。

---

## T2：前端门户可达性

**目标**：验证所有前端 Web 容器正常响应。

| 端点 | 预期 HTTP 状态 |
|------|--------------|
| `GET http://localhost:8001/` | 200 |
| `GET http://localhost:8002/` | 200 |
| `GET http://localhost:8003/` | 200 |
| `GET http://localhost:10901/` | 200 |

**断言**：4 个端口全部返回 200。

**失败排查**：
- 404 → nginx 配置或前端构建产物缺失
- 502 → 后端 API 容器未起
- 000 → 端口未映射或容器未启动

---

## T3：Admin Portal BFF → Identity 链路

**目标**：验证 Admin Portal 作为 BFF 能代理调用 Identity 并查询业务数据。

### T3.1 获取 admin cookie

| 项目 | 内容 |
|------|------|
| 请求 | `POST http://localhost:5002/api/admin/session/login` |
| Headers | `Content-Type: application/json` |
| Body | `{"username":"admin","password":"Qwer1234"}` |
| 预期 | HTTP 200，Set-Cookie 头返回 `.AspNetCore.Cookies` |

> ⚠️ 注意：Admin Portal 用 **cookie 认证**，不是 Bearer token。cookie 从 Identity 直接获取，不是从 Admin Portal 获取。

### T3.2 用 cookie 访问 Admin Portal 业务端点

| 端点 | 方法 | 预期状态 | 预期响应示例 |
|------|------|---------|------------|
| `/api/admin/students/grades` | GET | 200 | `[{"value":1,"label":"小学一年级"},...]` |
| `/api/admin/students` | GET | 200 | `{"items":[],"total":0,"page":1,"pageSize":20}` |
| `/api/admin/mistakes` | GET | 200 | `{"items":[],"total":0,...}` |
| `/api/admin/enum-options` | GET | 200 | `{"uploadStatuses":[...]}` |
| `/api/admin/oss-audit/status` | GET | 200 | `{"isRunning":false,"pendingCount":0}` |

**断言**：5 个端点全部返回 200。

**失败排查**：
- 500 + `Connection refused localhost:5005` → 触发踩坑 N2（✅ 已代码修复，重建镜像即可）
- 500 + `relation "OssAuditRecords" does not exist` → 触发踩坑 N3（✅ 已代码修复，重建镜像即可）
- 401 → cookie 失效，重新执行 T3.1

---

## T4：Student 图片上传链路（User Portal → Student → SeaweedFS）

**目标**：验证 User Portal BFF 能代理到 Student 服务，Student 能对接 SeaweedFS。

### T4.1 获取 student token

见 T1b。

### T4.2 User Portal API 健康检查

| 端点 | 预期 |
|------|------|
| `GET http://ruoyu-user-api:5003/`（内部） | 200，`"User WebApi is running."` |
| `GET http://ruoyu-user-api:5003/health` | 200，`"healthy"` |

### T4.3 直接访问 Student 服务

| 端点 | 预期 |
|------|------|
| `GET ${STUDENT_URL}/health` | 200，返回 `Healthy` |
| `GET ${STUDENT_URL}/api/students` | 200，`{"items":[],...}` |

`STUDENT_URL` 默认示例值为 `http://192.168.100.10:5005`，执行时必须覆盖为实际局域网地址。

### T4.4 SeaweedFS 可达性

| 端点 | 预期 |
|------|------|
| `curl -s -o /dev/null -w '%{http_code}' http://localhost:8333/` | 返回非 `000` 状态码，证明 S3 端口可达；未签名请求通常返回 403 |

**断言**：三端服务（User Portal、Student、SeaweedFS）均存活。

**当前状态**：本次执行到此为止，端到端图片上传未完成。如需补测，参考 `src/user_portal/docs/api.md` 和 `tests/integration/e2e/lib/test_helpers.py` 的 `upload_image()` 函数。

---

## T5：错题审核全链路（Admin → Mistake → Student → Teacher Portal）

**目标**：验证错题分配与审核的核心业务链路。

### T5.1 服务存活冒烟

| 端点 | 预期 |
|------|------|
| `GET ${MISTAKE_URL}/` | 200，`"Mistake WebAPI host is running."` |
| `GET http://localhost:10901/api/admin/mistakes` (带 cookie) | 200，`{"items":[],...}` |

**当前状态**：本次仅完成服务存活冒烟。完整流程需准备测试数据，参考 `tests/integration/e2e/01-manual-assignment.md`：

`MISTAKE_URL` 默认示例值为 `http://192.168.100.10:5007`，执行时必须覆盖为实际局域网地址。

1. 学生上传图片 → User Portal → Student 服务
2. Admin Portal 分配错题 → Mistake 服务
3. Teacher Portal 审核错题 → Mistake 服务
4. 审核通过触发图片迁移 `uploads/` → `mistakes/`

---

## T6：DocLibrary 文档上传 + 搜索

**目标**：验证 DocLibrary 服务 + OpenSearch 后端。

| 端点 | 预期 |
|------|------|
| `GET ${DOCLIBRARY_URL}/` | 200，返回 HTML 前端页面 |
| `GET ${DOCLIBRARY_URL}/health` | 200，`{"status":"healthy",...}` |
| `GET ${DOCLIBRARY_URL}/swagger` | 200，Swagger UI |
| `GET http://localhost:9200/_cluster/health` | 200，`{"status":"green",...}` |

**断言**：DocLibrary 服务 + OpenSearch 集群均 healthy。

**失败排查**：
- 503 + OpenSearch logs 报连接失败 → OpenSearch 容器未起
- 500 + `relation "document_parses" does not exist` → 触发踩坑 N6（✅ 已代码修复，重建镜像即可）

---

## T7：Homework / QuestionBank / Vocabulary 冒烟

**目标**：验证三个内部微服务正常响应。

| 端点 | 方法 | 预期 |
|------|------|------|
| `${HOMEWORK_URL}/`（默认示例为 `http://192.168.100.10:5009/`） | GET | 200，`"Homework WebAPI host is running."` |
| `http://ruoyu-questionbank:5007/` | GET | 200，HTML 前端页面 |
| `http://ruoyu-vocabulary:5008/` | GET | 200，`"Vocabulary WebAPI host is running."` |

**断言**：三服务均返回 200。

**失败排查**：
- Vocabulary 000 → 触发踩坑 N1（✅ 已代码修复，重建镜像即可）
- Homework 500 + 表不存在 → 触发踩坑 N6（✅ 已代码修复，重建镜像即可）
- QuestionBank 401 → 正常，需 JWT 认证

---

## T8：Identity Refresh Token 轮换

**目标**：验证 Identity 的 RefreshToken 链路（覆盖 `RefreshTokenService`，该服务无 UT 覆盖）。

### T8.1 用 T1a 的 refreshToken 换取新 accessToken

| 项目 | 内容 |
|------|------|
| 前置 | T1a 已通过，响应体中包含非空 `refreshToken` 字段 |
| 请求 | `POST http://localhost:5002/api/auth/token` |
| Headers | `Content-Type: application/json` |
| Body | `{"grantType":"refresh_token","refreshToken":"<T1a返回的refreshToken>"}` |
| 预期 | HTTP 200，`success=true`，新的 `accessToken` 非空且与原 token 不同 |
| 断言 | 新 `accessToken` 长度 > 500；`expiresIn` > 0 |

**失败排查**：
- `invalid_grant` → refreshToken 已过期或已被轮换（旧 token 失效）
- 500 + `relation "refresh_tokens" does not exist` → Identity 数据库迁移未完成

### T8.2 旧 refreshToken 不可重用（轮换验证）

| 项目 | 内容 |
|------|------|
| 前置 | T8.1 已成功，T8.1 使用的 refreshToken 应已失效 |
| 请求 | 用 T8.1 之前的 refreshToken 再次请求 |
| 预期 | HTTP 400 或 401，`success=false` |
| 断言 | 旧 refreshToken 被拒绝（防止重放） |

---

## T9：Admin Portal 学生详情链路（BFF 代理深度验证）

**目标**：验证 Admin Portal BFF 代理 Student 服务查询学生详情的链路（覆盖 Admin→Student BFF 代理路径，对应 `HomeworkProxyService` / `StudentController` 未测的 BFF 代理逻辑）。

### T9.1 查询学生列表分页

| 项目 | 内容 |
|------|------|
| 前置 | T3.1 已获取 admin cookie |
| 请求 | `GET http://localhost:10901/api/admin/students?page=1&pageSize=5` |
| Headers | `Cookie: <T3.1 的 cookie>` |
| 预期 | HTTP 200，响应体包含 `items` 数组和 `total` 数值 |
| 断言 | `items` 是数组（可为空）；`total` ≥ 0；`page` = 1 |

### T9.2 查询年级枚举

| 项目 | 内容 |
|------|------|
| 请求 | `GET http://localhost:10901/api/admin/students/grades` |
| Headers | `Cookie: <T3.1 的 cookie>` |
| 预期 | HTTP 200，响应体是数组，每项含 `value`（数字）和 `label`（中文年级名） |
| 断言 | 数组长度 > 0；首项 `value` 为正整数 |

---

## T10：DocLibrary 文档上传 + OpenSearch 索引 + doc-converter 验证

**目标**：验证 DocLibrary 的文档上传与搜索链路（覆盖 `DocumentAnalysisService` / `MinerUFileParseWorker` 未测的解析流水线），并验证 doc-converter 基础服务可用性及 Consul KV 配置注入。

### T10.1 DocLibrary 健康检查（含依赖状态）

| 项目 | 内容 |
|------|------|
| 请求 | `GET ${DOCLIBRARY_URL}/health` |
| 预期 | HTTP 200，JSON 包含 `"status":"healthy"` 及依赖项状态 |
| 断言 | `status` = `healthy`；OpenSearch 依赖可达 |

### T10.2 OpenSearch 索引列表

| 项目 | 内容 |
|------|------|
| 请求 | `GET ${OPENSEARCH_URL}/_cat/indices?v` |
| 预期 | HTTP 200，返回索引列表文本 |
| 断言 | 至少存在一个 doclibrary 相关索引（或返回空列表但无错误） |

### T10.3 doc-converter 健康检查（含 LibreOffice 状态）

| 项目 | 内容 |
|------|------|
| 前置 | doc-converter 容器已启动（`rebuild-and-test.sh` Phase 3.2） |
| 请求 | `GET ${DOC_CONVERTER_URL}/health` |
| 预期 | HTTP 200，JSON 包含 `"status":"ok"` 和 `"libreoffice":"available"` |
| 断言 | `status` = `ok`；`libreoffice` = `available` |
| 失败排查 | LibreOffice 未安装 → 检查 Dockerfile 是否包含 `libreoffice-writer/impress/calc` |

### T10.4 Consul KV FileConversion 配置验证

| 项目 | 内容 |
|------|------|
| 前置 | Consul 已启动，`service-endpoints.json` 已注入 KV |
| 请求 | `GET http://localhost:8500/v1/kv/config/ruoyu/service-endpoints.json?raw` (带 X-Consul-Token) |
| 预期 | JSON 中包含 `FileConversionService.Url = http://192.168.100.10:5050`（仓库示例） |
| 断言 | `FileConversionService.Url` 非空且为 DocLibrary 可达的 host 地址 |
| 失败排查 | seed 与 live KV 不一致 → 显式更新 live KV；仅重启 Consul不会覆盖已有值 |

**架构说明**：DocLibrary 启动时通过 `AddRuoyuConsulConfiguration` 从 Consul KV 读取 `FileConversionService:Url`，覆盖 `appsettings.json` 的默认值。这样 doc-converter 的地址由 Consul 集中管理，部署时可灵活调整。

`OPENSEARCH_URL` 与 `DOC_CONVERTER_URL` 的仓库示例分别为 `http://192.168.100.10:9200` 和 `http://192.168.100.10:5050`，执行时必须覆盖为实际地址。

---

## UT 覆盖盲区与后续补测建议

> 以下是基于 UT 覆盖分析得出的盲区清单，建议在后续迭代中逐步补测。

### 高优先级盲区（核心业务逻辑，建议优先补 UT）

| 盲区 | 涉及服务 | 未测类 | 风险 |
|------|---------|--------|------|
| Identity 刷新令牌 | Identity | `RefreshTokenService`、`RefreshTokenRepository` | Token 轮换/过期/吊销逻辑无 UT，仅靠 T8 集成测试覆盖 |
| Identity OTP 数据库存储 | Identity | `DbOtpService`、`OtpRepository` | 验证码生成/校验/重放防护无 UT |
| Mistake 上传轮询 | Mistake | `UploadPollingWorker`、`MistakeItemRepository` | 后台轮询/状态流转/幂等性无 UT |
| DocLibrary 解析流水线 | DocLibrary | `MinerUFileParseWorker`、`DocumentAnalysisService`、`DocumentParseService` | 文件解析/分块/索引建立无 UT |
| BFF GrpcClients | ruoyu.common | `MistakeHttpClient`、`StudentHttpClient` | HTTP 客户端重试/超时/错误码映射无 UT（完全无测试项目） |

### 中优先级盲区（BFF 门户控制器）

| 盲区 | 涉及服务 | 未测类 |
|------|---------|--------|
| User Portal 作业代理 | User Portal | `HomeworkProxyService`、`StudentHomeworkController`、`HomeworkController` |
| Teacher Portal 作业管理 | Teacher Portal | `HomeworkProxyService`、`TeacherDbService`、`HomeworkController`、`AdminHomeworkController` |

### 低优先级盲区（Repository 层）

全项目 28 个 Repository 类中仅 `ImageFingerprintRepository` 有 UT，其余 27 个均无。建议对包含复杂查询逻辑的 Repository（如 `AccountRepository`、`HomeworkDailySubmissionRepository`）优先补集成测试。

---

## 输出报告

测试结束后，报告应包含：

1. **环境信息**：VM IP（脱敏）、Docker 版本、磁盘使用、Docker Root Dir
2. **部署结果表**：每个容器名/状态/端口
3. **健康检查汇总**：宿主机 + 内部服务
4. **Consul 服务注册清单**（预期为空，见 1.4 节已知陷阱）
5. **联调测试结果**：T1-T10 通过/失败 + 关键日志摘要
6. **已知问题**：本档已知陷阱 vs 新发现问题
7. **下一步建议**

报告位置：`/mnt/data1/deployment-report.md`（脚本自动生成）
