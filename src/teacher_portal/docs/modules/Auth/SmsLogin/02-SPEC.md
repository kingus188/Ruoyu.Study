# 短信登录 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为教师，我希望通过手机号和短信验证码登录系统，以便访问教师端功能。

补充约束：
- 手机号必须为 11 位
- 手机号必须在 teacher_accounts 表中存在
- Identity 返回的角色中必须包含 "teacher"

## 功能要求清单

- [ ] FR-01：接受手机号，发送短信验证码（当前为占位实现，仅记录日志）
- [ ] FR-02：接受手机号和验证码，调用 Identity Service 获取 Token
- [ ] FR-03：验证手机号是否在教师表中，非教师返回拒绝
- [ ] FR-04：验证 Identity 返回角色是否包含 teacher
- [ ] FR-05：登录成功后更新 teacher_accounts 的 user_id
- [ ] FR-06：登录成功后查询关联的学生列表
- [ ] FR-07：Student Service 查询失败时降级处理

## 详细的验收标准

### AC-FR-01：发送验证码
- Given 手机号为 "13800138000"
- When 调用 POST /api/auth/send-sms-code
- Then 返回 200，success=true，message="验证码已发送"

### AC-FR-01-Invalid：手机号格式错误
- Given 手机号为空或非 11 位
- When 调用 POST /api/auth/send-sms-code
- Then 返回 400，success=false

### AC-FR-02：正常登录
- Given 手机号在教师表中、验证码正确、Identity 返回成功且角色包含 teacher
- When 调用 POST /api/auth/sms-login
- Then 返回 200，包含 accessToken、refreshToken、userInfo、students

### AC-FR-03：非教师手机号
- Given 手机号不在 teacher_accounts 表中
- When 调用 POST /api/auth/sms-login
- Then 返回 200，success=false，message="该账号暂无教师权限"

### AC-FR-04：角色验证失败
- Given Identity 返回 Token 但角色不包含 teacher
- When 调用 POST /api/auth/sms-login
- Then 返回 200，success=false，message="教师权限验证失败"

### AC-FR-05：更新 user_id
- Given 教师表中存在该手机号但 user_id 为空
- When 登录成功且 Identity 返回 userId
- Then teacher_accounts 表中该记录的 user_id 被更新

### AC-FR-06-07：学生列表降级
- Given 登录成功但 Student Service 不可用
- When 调用 POST /api/auth/sms-login
- Then 返回登录成功，HasStudent=false，Students=[]

## 非功能需求

- Identity HTTP 客户端超时：10 秒（通过 AddHttpClient("IdentityService") 配置）
- Identity HTTP 调用失败（HttpRequestException 或非成功状态码）→ 502 Bad Gateway
- Identity 业务失败（success=false）→ 返回 200 + success=false + message
- Student Service 查询失败降级，不阻塞登录主流程

## 测试策略

- 单元测试覆盖：输入验证、教师身份检查
- 当前无测试覆盖：HTTP 调用链路、Token 解析、学生列表降级 [当前无测试覆盖]
