# HumanReview — user_portal

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-01 | SMS 验证码未校验（无 OTP 检查） | AuthController.cs | 待修复 | |
| HR-02 | 图片端点未认证 | ImageController.cs | 待修复 | |
| HR-03 | SSO refreshToken 泄露在 URL 中 | AuthController.cs | 待修复 | |
| HR-04 | AdminApiKey 明文传输 | AdminController.cs | 待修复 | |

## P1 — 应尽快修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-05 | gRPC Channel 无重连逻辑 | 多处 | 待修复 | |
| HR-06 | 单文件包含多个类型 | 多处 | 待修复 | |
| HR-07 | 分页逻辑错误 | 多处 | 待修复 | |
| HR-08 | 内存缓存无大小限制 | 多处 | 待修复 | |
| HR-09 | JWT 解码未验证签名 | 前端代码 | 待修复 | |
| HR-10 | iframe XSS 风险 | 前端代码 | 待修复 | |
