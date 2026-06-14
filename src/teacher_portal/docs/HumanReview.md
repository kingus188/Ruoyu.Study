# HumanReview — teacher_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-01 | SSO 端点 XSS 注入（AuthController.cs:293-308） | (推荐) 对所有用户输入 HTML 编码 + 设置 Content-Security-Policy 头 | 使用 Razor 引擎渲染，自动转义 | 暂不处理，当前输入源可控 |
| HR-02 | 敏感凭据硬编码于 appsettings.json | (推荐) 改用环境变量 + Docker secrets，appsettings 只保留占位符 | 使用 Azure Key Vault / HashiCorp Vault | 暂不处理，当前仅开发环境 |
| HR-03 | ImageController 匿名访问 + 路径遍历风险 | (推荐) 添加 [Authorize] + 路径规范化校验（拒绝 .. 和绝对路径） | 改用 gRPC presigned URL 代理，不直接暴露路径 | 暂不处理，当前仅内网访问 |
| HR-04 | Admin API Key 明文传输（AdminController.cs:427-441） | (推荐) 改用 HMAC 签名 + 请求时间戳防重放 | 改用 mTLS 双向认证 | 暂不处理，当前仅内网使用 |

## P1 — 应尽快修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-05 | MistakeController N+1 gRPC 调用 + 全表获取 | (推荐) 使用 gRPC 分页接口 + 批量查询，避免循环调用 | 在 Mistake 服务新增批量查询 RPC | 暂不处理，当前数据量小 |
| HR-06 | ReturnMistake 非原子操作（DB 更新与 OSS 操作不一致） | (推荐) 使用 Saga 模式：先 DB 后 OSS，失败时补偿回滚 | 使用 Outbox 模式保证最终一致性 | 暂不处理，当前驳回场景少 |
| HR-07 | 前端 Token 无自动刷新，过期后需重新登录 | (推荐) 实现 silent refresh + refresh token 轮换 | 使用短期 access token + 长期 refresh token | 暂不处理，用户可手动重新登录 |
| HR-08 | SendSmsCode 无速率限制，可被滥用 | (推荐) 添加 IP + 手机号维度的速率限制中间件 | 使用 Redis 计数器实现滑动窗口限流 | 暂不处理，当前用户量小 |
| HR-09 | gRPC Channel 未释放，连接泄漏 | (推荐) 改用 AddGrpcClient DI 注册，框架自动管理生命周期 | 实现 IDisposable，在应用关闭时释放 | 暂不处理，当前长驻进程影响小 |
