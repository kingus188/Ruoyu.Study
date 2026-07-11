# HumanReview — user_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

### HR-01: SMS 验证码未校验

- **问题**：AuthController 登录接口未校验 SMS 验证码，任意手机号可直接登录
- **A** (推荐)：对接 Identity 服务 OTP 校验接口，验证码必须匹配才能登录
- **B**：在本地缓存验证码，发送后校验
- **C**：暂不处理，依赖外部 OTP 服务上线
- **批复**：

### HR-02: 图片端点未认证

- **问题**：ImageController 无 [Authorize] 属性，任何人可通过 presigned URL 访问图片
- **A** (推荐)：添加 [Authorize] + 用户身份与图片归属校验
- **B**：改用短期 presigned URL + Referer 校验
- **C**：暂不处理，依赖内网隔离
- **批复**：

### HR-03: SSO refreshToken 泄露在 URL 中

- **问题**：AuthController SSO 回调将 refreshToken 放在 URL 参数中，可被日志/Referer 捕获
- **A** (推荐)：改用 HTTP-only Cookie 或 POST body 传递 refreshToken
- **B**：使用短期授权码模式替代 refreshToken
- **C**：暂不处理
- **批复**：

### HR-04: AdminApiKey 明文传输

- **问题**：AdminController 使用明文 API Key 传输，无加密无签名
- **A** (推荐)：改用 HMAC 签名 + 时间戳防重放
- **B**：改用 mTLS 双向认证
- **C**：暂不处理，当前仅内网使用
- **批复**：

## P1 — 应尽快修复

### HR-05: gRPC Channel 无重连逻辑

- **问题**：gRPC Channel 未配置重连参数，连接断开后服务不可用
- **A** (推荐)：配置 SocketsHttpHandler 重连参数 + GrpcChannel 重试策略
- **B**：使用 Polly 重试策略包装 gRPC 调用
- **C**：暂不处理，Docker 环境相对稳定
- **批复**：

### HR-06: 单文件包含多个类型

- **问题**：多个文件违反单一职责，一个文件定义多个类/接口
- **A** (推荐)：每个类型拆分到独立文件
- **B**：按功能分组，每组一个文件
- **C**：暂不处理，不影响功能
- **批复**：

### HR-07: 分页逻辑错误

- **问题**：分页实现可能存在越界或重复数据问题
- **A** (推荐)：统一分页工具类，修复 offset/limit 计算
- **B**：使用 EF Core Skip/Take 标准分页
- **C**：暂不处理，当前数据量小
- **批复**：

### HR-08: 内存缓存无大小限制

- **问题**：IMemoryCache 使用无 SizeLimit 配置，极端情况可能 OOM
- **A** (推荐)：使用 IMemoryCache + SizeLimit + CompactOnPressure
- **B**：引入 Redis 分布式缓存
- **C**：暂不处理，缓存数据量小
- **批复**：

### HR-09: JWT 解码未验证签名

- **问题**：前端 JWT 解码未验证签名，攻击者可伪造 token 内容
- **A** (推荐)：使用 jose/jwt 库验证签名，从 Identity JWKS 端点获取公钥
- **B**：后端代理验证 JWT，前端不自行解码
- **C**：暂不处理
- **批复**：

### HR-10: iframe XSS 风险

- **问题**：前端使用 iframe 但未设置 CSP 和 sandbox 属性，存在 XSS 注入风险
- **A** (推荐)：添加 Content-Security-Policy 头 + iframe sandbox 属性
- **B**：移除 iframe，改用组件化加载
- **C**：暂不处理，当前无外部输入
- **批复**：

### HR-11: homework 后端未从 JWT 解析 studentId

- **问题**：homework 服务打卡端点 `GetCalendar(id, studentId)` / `DailySubmitRequest.StudentId` / `SubmitHomeworkHttpRequest.StudentId` 均要求前端传 `studentId`，未从 JWT claim 解析。前端需从 `useAuth.selectedStudent.id` 获取并传递，存在伪造身份风险（02-SPEC NFR-01 理想态要求 JWT 解析）。
- **影响**：前端实现依赖 `selectedStudent` 非空，且无法在后端强校验请求方 == 作业所有者。
- **A** (推荐)：后端打卡/提交端点改为从 `HttpContext.User` claims 解析 `studentId`（参考 `PeriodicCheckInEndpoints.ResolveTeacherId` 模式），`studentId` 参数改为可选 fallback
- **B**：BFF 层注入 `studentId` claim（需改 user_portal BFF）
- **C**：暂不处理，前端适配现状
- **批复**：
