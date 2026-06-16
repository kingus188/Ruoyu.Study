# 07 - DocRetrieval JWKS 认证端到端验证

## 背景

2026-06-16 发现：DocRetrieval 管理后台登录成功后，调用 `/admin/documents` 返回 401。

**根因**：Identity Client SDK 中 `ConfigurationManager` + `HttpDocumentRetriever` 在 Docker 容器内静默失败（TCP 连通、HTTP 可达，但 .NET 内部的 `HttpDocumentRetriever` 行为异常）。替换为普通 `HttpClient` 手动获取 JWKS 后解决。

**教训**：
- `ConfigurationManager` / `HttpDocumentRetriever` 在容器环境中有不可预测的行为
- JWKS 获取失败时无日志输出，排查困难
- 此前无端到端认证集成测试覆盖此路径

## 测试目标

验证"微服务通过 Identity Client SDK 接入认证"的完整链路：

```
浏览器 → 登录(POST /admin/auth/login) → gRPC → Identity 签发 JWT
浏览器 → 调用 API(GET /admin/documents, Bearer token) → JWT 验证(JWKS) → 200 OK
```

## 前置条件

- Identity 服务运行中（gRPC 5001, HTTP 5002）
- DocRetrieval 服务运行中（HTTP 5012）
- 两个容器在同一 Docker 网络（ruoyu-net）
- 已有管理员账号（admin / Qwer1234）

## 测试用例

### Case 1: 登录成功并获取 JWT

**步骤**：
```bash
curl -s -X POST http://<host>:5012/admin/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"Qwer1234"}'
```

**预期**：
- HTTP 200
- `success: true`
- `data.accessToken` 非空，长度 > 100
- `data.expiresIn: 7200`
- `data.userInfo.username: "admin"`

### Case 2: JWT Token 结构正确

**步骤**：从 Case 1 获取 accessToken，解码 header 和 payload（Base64Url）。

**预期**：
- Header: `alg: "RS256"`, `kid` 非空
- Payload:
  - `iss: "QuantumZhou.Identity"`
  - `aud: "QuantumZhou.microservices"`
  - `exp` = 当前时间 + 7200 秒（误差 < 60 秒）
  - `sub` 或 `nameidentifier` 包含用户 ID

### Case 3: JWKS 端点返回有效密钥

**步骤**：
```bash
curl -s http://<host>:10891/.well-known/jwks
```

**预期**：
- HTTP 200
- Content-Type: application/json
- `keys` 数组长度 >= 1
- 每个 key 包含: `kty: "RSA"`, `use: "sig"`, `kid`, `alg: "RS256"`, `n`, `e`
- Token header 中的 `kid` 在 JWKS `keys` 数组中能找到匹配项

### Case 4: Token kid 与 JWKS kid 匹配

**步骤**：
1. 从 Case 1 获取 token，解码 header 取 `kid`
2. 从 Case 3 获取 JWKS，取所有 key 的 `kid`
3. 比较

**预期**：Token header 的 `kid` 存在于 JWKS 的 `keys` 数组中。

### Case 5: 受保护 API 使用有效 token 返回 200

**步骤**：
```bash
curl -s -w "\n%{http_code}" http://<host>:5012/admin/documents?page=1&pageSize=5 \
  -H "Authorization: Bearer <accessToken>"
```

**预期**：
- HTTP 200
- 响应包含 `success: true` 和 `data` 数组

### Case 6: 受保护 API 无 token 返回 401

**步骤**：
```bash
curl -s -w "\n%{http_code}" http://<host>:5012/admin/documents?page=1&pageSize=5
```

**预期**：
- HTTP 401

### Case 7: 受保护 API 使用过期 token 返回 401

**步骤**：构造一个已过期的 JWT（exp 设为过去时间），用 JWKS 中的私钥签名。由于我们没有私钥，此 case 需要等待 token 过期或使用 MockIdentity。

**预期**：HTTP 401

### Case 8: 容器内部 JWKS 可达性

**步骤**：
```bash
docker exec ruoyu-docretrieval bash -c '
exec 3<>/dev/tcp/ruoyu-identity/5002
echo -e "GET /.well-known/jwks HTTP/1.1\r\nHost: ruoyu-identity:5002\r\nConnection: close\r\n\r\n" >&3
cat <&3
'
```

**预期**：
- HTTP 200
- 响应包含有效的 JWKS JSON

### Case 9: DocRetrieval 启动日志确认 JWKS 加载

**步骤**：
```bash
docker logs ruoyu-docretrieval 2>&1 | grep -i "jwks"
```

**预期**：
- 包含 `正在从 ... 获取 JWKS...`
- 包含 `已加载 RSA 密钥: kid=...`
- 包含 `JWKS 获取成功: 共 N 个签名密钥`
- 不包含 `JWKS 获取失败` 或 `JWKS 预热失败`

## 自动化方式

Case 1-6 可以用 JwksProbe 工具一键验证：

```powershell
.\JwksProbe.exe http://192.168.56.5:5012 http://192.168.56.5:10891 admin Qwer1234
```

Case 8-9 需要在 Docker 宿主机上手动执行。

## 回归检查清单

当以下变更发生时，必须执行本测试：

- [ ] Identity Client SDK (`QuantumZhou.Identity.Client`) 代码变更
- [ ] Identity 服务的 JWKS 端点实现变更
- [ ] Identity RSA 密钥管理逻辑变更
- [ ] DocRetrieval 的 Dockerfile 或部署脚本变更
- [ ] Docker 网络配置变更
- [ ] .NET 运行时版本升级
