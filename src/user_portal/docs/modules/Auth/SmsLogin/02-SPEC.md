# 短信登录 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为学生用户，我希望通过手机号和短信验证码登录系统，以便访问我的学习数据和错题管理功能。

补充约束：Student Service 查询失败时降级处理，不影响登录主流程。

## 功能要求清单

- [ ] FR-01：接受短信验证码发送请求，校验手机号格式（当前不接入真实短信网关，仅校验格式后返回 success=true；验证码由 Identity Service 在 sms-login 时校验）
- [ ] FR-02：通过 Identity Service HTTP `POST /api/auth/token`（grant_type=sms）完成短信登录认证
- [ ] FR-03：登录成功后查询用户关联的学生列表
- [ ] FR-04：通过 JWT Token 获取当前用户信息和学生列表
- [ ] FR-05：Student Service 不可用时降级返回 hasStudent=false

## 详细的验收标准

### AC-FR-01：发送短信验证码

- **Given** 请求中包含 11 位手机号
- **When** 调用 POST /api/auth/send-sms-code
- **Then** 返回 200，body 包含 success=true

- **Given** 请求中手机号不是 11 位
- **When** 调用 POST /api/auth/send-sms-code
- **Then** 返回 400，body 包含 success=false

### AC-FR-02：SMS 登录认证

- **Given** 手机号和验证码非空，Identity Service 返回成功
- **When** 调用 POST /api/auth/sms-login
- **Then** 返回 200，包含 accessToken、refreshToken、userInfo

- **Given** Identity Service 返回失败（success=false）
- **When** 调用 POST /api/auth/sms-login
- **Then** 返回 200，success=false，包含错误信息

- **Given** Identity Service 不可用（HttpRequestException / 非 2xx 响应）
- **When** 调用 POST /api/auth/sms-login
- **Then** 返回 502 Bad Gateway

### AC-FR-03：查询关联学生列表

- **Given** 登录成功且 Student Service 返回学生列表
- **When** sms-login 响应构建完成
- **Then** hasStudent=true，students 列表包含学生 ID、姓名、年级、是否默认

### AC-FR-04：获取当前用户信息

- **Given** 请求携带有效 JWT Token
- **When** 调用 GET /api/auth/me
- **Then** 返回 200，包含 userId、username、authMethod、学生列表

- **Given** 请求未携带 Token
- **When** 调用 GET /api/auth/me
- **Then** 返回 401 Unauthorized

### AC-FR-05：Student Service 降级

- **Given** Student Service 不可用（RpcException）
- **When** sms-login 或 /me 查询学生列表
- **Then** 登录/查询仍成功，hasStudent=false，students=[]

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | send-sms-code 和 sms-login 允许匿名访问；/me 需要认证 |
| 可靠性 | Student Service 故障不影响登录主流程 |
| 可观测性 | Student Service 查询失败记录 Warning 日志；Identity Service 调用失败记录 Error 日志 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：Identity Service 不可用、Student Service 不可用、手机号格式错误、空手机号/验证码
- 测试环境：使用 CustomWebApplicationFactory + Identity HTTP Mock（HttpMessageHandler）+ Student gRPC Mock
