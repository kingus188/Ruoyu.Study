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
- 500 + `Connection refused localhost:5005` → 触发踩坑 N2，执行 [scripts/fix-admin-portal.sh](./scripts/fix-admin-portal.sh)
- 500 + `relation "OssAuditRecords" does not exist` → 触发踩坑 N3，执行 [scripts/init-db-tables.sh](./scripts/init-db-tables.sh)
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
| `GET http://ruoyu-student:5005/` | 200 |
| `GET http://ruoyu-student:5005/api/students` | 200，`{"items":[],...}` |

### T4.4 SeaweedFS 可达性

| 端点 | 预期 |
|------|------|
| `curl -o /dev/null -w "%{http_code}" http://localhost:8333/` | 000（S3 协议，端口已开即视为正常） |
| `curl -u seaweedfs_admin:seaweedfs_admin http://localhost:8333/` | 返回 S3 bucket XML 列表 |

**断言**：三端服务（User Portal、Student、SeaweedFS）均存活。

**当前状态**：本次执行到此为止，端到端图片上传未完成。如需补测，参考 `src/user_portal/docs/api.md` 和 `tests/integration/e2e/lib/test_helpers.py` 的 `upload_image()` 函数。

---

## T5：错题审核全链路（Admin → Mistake → Student → Teacher Portal）

**目标**：验证错题分配与审核的核心业务链路。

### T5.1 服务存活冒烟

| 端点 | 预期 |
|------|------|
| `GET http://ruoyu-mistake:5007/` | 200，`"Mistake WebAPI host is running."` |
| `GET http://localhost:10901/api/admin/mistakes` (带 cookie) | 200，`{"items":[],...}` |

**当前状态**：本次仅完成服务存活冒烟。完整流程需准备测试数据，参考 `tests/integration/e2e/01-manual-assignment.md`：

1. 学生上传图片 → User Portal → Student 服务
2. Admin Portal 分配错题 → Mistake 服务
3. Teacher Portal 审核错题 → Mistake 服务
4. 审核通过触发图片迁移 `uploads/` → `mistakes/`

---

## T6：DocLibrary 文档上传 + 搜索

**目标**：验证 DocLibrary 服务 + OpenSearch 后端。

| 端点 | 预期 |
|------|------|
| `GET http://localhost:5012/` | 200，返回 HTML 前端页面 |
| `GET http://localhost:5012/health` | 200，`{"status":"healthy",...}` |
| `GET http://localhost:5012/swagger` | 200，Swagger UI |
| `GET http://localhost:9200/_cluster/health` | 200，`{"status":"green",...}` |

**断言**：DocLibrary 服务 + OpenSearch 集群均 healthy。

**失败排查**：
- 503 + OpenSearch logs 报连接失败 → OpenSearch 容器未起
- 500 + `relation "document_parses" does not exist` → 触发踩坑 N6，执行 [scripts/init-db-tables.sh](./scripts/init-db-tables.sh)

---

## T7：Homework / QuestionBank / Vocabulary 冒烟

**目标**：验证三个内部微服务正常响应。

| 端点 | 方法 | 预期 |
|------|------|------|
| `http://ruoyu-homework:5009/` | GET | 200，`"Homework WebAPI host is running."` |
| `http://ruoyu-questionbank:5007/` | GET | 200，HTML 前端页面 |
| `http://ruoyu-vocabulary:5008/` | GET | 200，含 "Communication with gRPC endpoints..." 消息 |

> ⚠️ Vocabulary 返回的 "Communication with gRPC endpoints must be made through a gRPC client." 是 gRPC 兼容中间件的默认消息，服务本身在 HTTP 上运行正常，**不算故障**。

**断言**：三服务均返回 200。

**失败排查**：
- Vocabulary 000 → 触发踩坑 N1，执行 [scripts/fix-vocabulary-port.sh](./scripts/fix-vocabulary-port.sh)
- Homework 500 + 表不存在 → 触发踩坑 N6，执行 [scripts/init-db-tables.sh](./scripts/init-db-tables.sh)
- QuestionBank 401 → 正常，需 JWT 认证

---

## 输出报告

测试结束后，报告应包含：

1. **环境信息**：VM IP（脱敏）、Docker 版本、磁盘使用、Docker Root Dir
2. **部署结果表**：每个容器名/状态/端口
3. **健康检查汇总**：宿主机 + 内部服务
4. **Consul 服务注册清单**（预期为空，见 1.4 节已知陷阱）
5. **联调测试结果**：T1-T7 通过/失败 + 关键日志摘要
6. **已知问题**：本档已知陷阱 vs 新发现问题
7. **下一步建议**

报告位置：`/mnt/data1/deployment-report.md`（脚本自动生成）
