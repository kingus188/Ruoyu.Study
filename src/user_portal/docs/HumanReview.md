# HumanReview — user_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-01 | SMS 验证码未校验（无 OTP 检查），任意手机号可直接登录 | (推荐) 对接 Identity 服务 OTP 校验接口，验证码必须匹配才能登录 | 在本地缓存验证码，发送后校验 | 暂不处理，依赖外部 OTP 服务上线 |
| HR-02 | 图片端点未认证，任何人可访问 presigned URL | (推荐) 添加 [Authorize] + 用户身份与图片归属校验 | 改用短期 presigned URL + Referer 校验 | 暂不处理，依赖内网隔离 |
| HR-03 | SSO refreshToken 泄露在 URL 中（可被日志/Referer 捕获） | (推荐) 改用 HTTP-only Cookie 或 POST body 传递 refreshToken | 使用短期授权码模式替代 refreshToken | 暂不处理 |
| HR-04 | AdminApiKey 明文传输，无加密无签名 | (推荐) 改用 HMAC 签名 + 时间戳防重放 | 改用 mTLS 双向认证 | 暂不处理，当前仅内网使用 |

## P1 — 应尽快修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-05 | gRPC Channel 无重连逻辑，连接断开后服务不可用 | (推荐) 配置 SocketsHttpHandler 重连参数 + GrpcChannel 重试策略 | 使用 Polly 重试策略包装 gRPC 调用 | 暂不处理，Docker 环境相对稳定 |
| HR-06 | 单文件包含多个类型，违反单一职责 | (推荐) 每个类型拆分到独立文件 | 按功能分组，每组一个文件 | 暂不处理，不影响功能 |
| HR-07 | 分页逻辑错误（可能越界或重复） | (推荐) 统一分页工具类，修复 offset/limit 计算 | 使用 EF Core Skip/Take 标准分页 | 暂不处理，当前数据量小 |
| HR-08 | 内存缓存无大小限制，可能 OOM | (推荐) 使用 IMemoryCache + SizeLimit + CompactOnPressure | 引入 Redis 分布式缓存 | 暂不处理，缓存数据量小 |
| HR-09 | JWT 解码未验证签名，可被伪造 | (推荐) 使用 jose/jwt 库验证签名，从 Identity JWKS 端点获取公钥 | 后端代理验证 JWT，前端不自行解码 | 暂不处理 |
| HR-10 | iframe XSS 风险，未设置 CSP 和 sandbox | (推荐) 添加 Content-Security-Policy 头 + iframe sandbox 属性 | 移除 iframe，改用组件化加载 | 暂不处理，当前无外部输入 |
