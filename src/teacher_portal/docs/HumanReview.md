# HumanReview — teacher_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

### HR-01: SSO 端点 XSS 注入

- **问题**：AuthController.cs:293-308 SSO 回调端点直接使用用户输入拼接响应，存在 XSS 注入风险
- **A** (推荐)：对所有用户输入 HTML 编码 + 设置 Content-Security-Policy 头
- **B**：使用 Razor 引擎渲染，自动转义
- **C**：暂不处理，当前输入源可控
- **批复**：

### HR-02: 敏感凭据硬编码于 appsettings.json

- **问题**：appsettings.json 包含硬编码的敏感凭据（数据库密码、API Key 等）
- **A** (推荐)：改用环境变量 + Docker secrets，appsettings 只保留占位符
- **B**：使用 Azure Key Vault / HashiCorp Vault
- **C**：暂不处理，当前仅开发环境
- **批复**：

### HR-03: ImageController 匿名访问 + 路径遍历风险

- **问题**：ImageController 无认证，且直接使用用户传入的路径参数，存在路径遍历风险
- **A** (推荐)：添加 [Authorize] + 路径规范化校验（拒绝 .. 和绝对路径）
- **B**：改用 gRPC presigned URL 代理，不直接暴露路径
- **C**：暂不处理，当前仅内网访问
- **批复**：

### HR-04: Admin API Key 明文传输

- **问题**：AdminController.cs:427-441 使用明文 API Key 传输，无加密无签名
- **A** (推荐)：改用 HMAC 签名 + 请求时间戳防重放
- **B**：改用 mTLS 双向认证
- **C**：暂不处理，当前仅内网使用
- **批复**：

## P1 — 应尽快修复

### HR-05: MistakeController N+1 gRPC 调用 + 全表获取

- **问题**：MistakeController 循环调用 gRPC 获取关联数据，且部分接口获取全表数据
- **A** (推荐)：使用 gRPC 分页接口 + 批量查询，避免循环调用
- **B**：在 Mistake 服务新增批量查询 RPC
- **C**：暂不处理，当前数据量小
- **批复**：

### HR-06: ReturnMistake 非原子操作

- **问题**：MistakeController.ReturnMistake 中 DB 更新与 OSS 操作不在同一事务，可能不一致
- **A** (推荐)：使用 Saga 模式：先 DB 后 OSS，失败时补偿回滚
- **B**：使用 Outbox 模式保证最终一致性
- **C**：暂不处理，当前退回场景少
- **批复**：

### HR-07: 前端 Token 无自动刷新

- **问题**：前端 Token 过期后无自动刷新机制，用户需手动重新登录
- **A** (推荐)：实现 silent refresh + refresh token 轮换
- **B**：使用短期 access token + 长期 refresh token
- **C**：暂不处理，用户可手动重新登录
- **批复**：

### HR-08: SendSmsCode 无速率限制

- **问题**：AuthController.SendSmsCode 无速率限制，可被滥用发送大量短信
- **A** (推荐)：添加 IP + 手机号维度的速率限制中间件
- **B**：使用 Redis 计数器实现滑动窗口限流
- **C**：暂不处理，当前用户量小
- **批复**：

### HR-09: gRPC Channel 未释放

- **问题**：gRPC Channel 手动创建但未在应用关闭时释放，连接泄漏
- **A** (推荐)：改用 AddGrpcClient DI 注册，框架自动管理生命周期
- **B**：实现 IDisposable，在应用关闭时释放
- **C**：暂不处理，当前长驻进程影响小
- **批复**：
