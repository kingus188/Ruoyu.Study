# HumanReview — teacher_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-01 | SSO 端点 XSS 注入 | AuthController.cs:293-308 | 待修复 | |
| HR-02 | 敏感凭据硬编码于 appsettings.json | appsettings.json | 待修复 | |
| HR-03 | ImageController 匿名访问 + 路径遍历 | ImageController.cs | 待修复 | |
| HR-04 | Admin API Key 明文传输 | AdminController.cs:427-441 | 待修复 | |

## P1 — 应尽快修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-05 | MistakeController N+1 gRPC 调用 + 全表获取 | MistakeController.cs | 待修复 | |
| HR-06 | ReturnMistake 非原子操作 | MistakeController.cs | 待修复 | |
| HR-07 | 前端 Token 无自动刷新 | 前端代码 | 待修复 | |
| HR-08 | SendSmsCode 无速率限制 | AuthController.cs | 待修复 | |
| HR-09 | gRPC Channel 未释放 | 多处 | 待修复 | |
