# 07 — DocLibrary Identity 管理员 Cookie/JWKS 验证

## 目标

验证完整链路：

```text
Browser/curl
  -> DocLibrary POST /admin/auth/login
  -> Identity POST /api/auth/token
  -> DocLibrary OIDC/JWKS 验证签名、issuer、audience、有效期、role=admin
  -> HttpOnly Access/Refresh Cookie
  -> /admin/* 管理 API
```

## 前置条件

- Identity HTTP 5002 与 DocLibrary HTTP 5012 正常运行
- DocLibrary 容器能够通过局域网地址访问 Identity
- Identity 已配置 `AdminBootstrap:Username` 和 `ADMIN_BOOTSTRAP_PASSWORD`
- DocLibrary `IdentityService:Authority` 指向可达的 Identity 局域网地址
- 测试时通过本地环境变量提供管理员密码，不把密码写入本文档或命令历史

示例：

```bash
read -s -p "Identity admin password: " ADMIN_PASSWORD
echo
DOCLIBRARY_URL="${DOCLIBRARY_URL:-http://192.168.100.10:5012}"
IDENTITY_URL="${IDENTITY_URL:-http://192.168.100.10:5002}"
```

仓库中的 `192.168.100.10` 是示例内网地址，执行前应通过环境变量替换为实际地址。

## Case 1：匿名入口

```bash
curl -i "${DOCLIBRARY_URL%/}/"
curl -i "${DOCLIBRARY_URL%/}/health"
```

预期：静态入口和健康检查不是 401；健康检查为 200。

## Case 2：未登录管理 API

```bash
curl -i "${DOCLIBRARY_URL%/}/admin/document-files"
```

预期：401。

## Case 3：管理员登录

```bash
curl -i -X POST "${DOCLIBRARY_URL%/}/admin/auth/login" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"admin\",\"password\":\"${ADMIN_PASSWORD}\"}" \
  -c doclibrary.cookies
```

预期：

- 200
- 响应 JSON 不含 `accessToken`、`refreshToken` 或 Cookie值
- `Set-Cookie` 包含 `doclibraryAccessToken` 和 `doclibraryRefreshToken`
- 两个 Cookie 都有 HttpOnly、SameSite=Strict

## Case 4：错误密码

使用错误密码重复 Case 3。

预期：401、统一错误消息、无认证 Cookie；响应不说明账户是否存在。

## Case 5：普通账户

使用有效普通 Identity 账户登录。

预期：403、无认证 Cookie。

## Case 6：管理员会话

```bash
curl -i "${DOCLIBRARY_URL%/}/admin/auth/session" -b doclibrary.cookies
curl -i "${DOCLIBRARY_URL%/}/admin/document-files" -b doclibrary.cookies
```

预期：均为 200，session roles 包含 `admin`，响应不含 Token。

## Case 7：刷新轮换

```bash
curl -i -X POST "${DOCLIBRARY_URL%/}/admin/auth/refresh" \
  -b doclibrary.cookies \
  -c doclibrary.cookies
```

预期：200，两个 Cookie 被轮换，响应不含 Token。

## Case 8：登出

```bash
curl -i -X POST "${DOCLIBRARY_URL%/}/admin/auth/logout" \
  -b doclibrary.cookies \
  -c doclibrary.cookies

curl -i "${DOCLIBRARY_URL%/}/admin/document-files" -b doclibrary.cookies
```

预期：登出 200，后续管理请求 401。

## Case 9：QuestionBank internal API

```bash
curl -i "${DOCLIBRARY_URL%/}/internal/question-bank/document-parses" \
  -H "X-DocLibrary-Service-Key: ${QUESTIONBANK_SERVICE_KEY}"
```

预期：正确服务密钥 200；缺少或错误密钥 401。管理员 Cookie不能替代该服务密钥。

## Case 10：容器内 OIDC/JWKS 可达

```bash
docker exec ruoyu-doclibrary wget -qO- \
  "${IDENTITY_URL%/}/.well-known/openid-configuration"

docker exec ruoyu-doclibrary wget -qO- \
  "${IDENTITY_URL%/}/.well-known/jwks"
```

预期：discovery 和 JWKS 均返回 200 JSON，JWKS 至少包含一把 RS256 公钥。

## 回归触发条件

- DocLibrary Identity/JWT/Cookie 配置变化
- Identity discovery、JWKS、Token或 bootstrap admin 角色逻辑变化
- DocLibrary Docker/网络配置变化
- QuestionBank internal 服务密钥策略变化
