# 用户管理 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为系统管理员，我希望管理用户账户，以便维护系统中的用户信息。

## 功能要求清单

- [ ] FR-01: 管理员登录（POST /api/admin/session/login）
- [ ] FR-02: 获取当前会话（GET /api/admin/session/me）
- [ ] FR-03: 管理员登出（POST /api/admin/session/logout）
- [ ] FR-04: 查询用户列表（GET /api/admin/users）
- [ ] FR-05: 创建密码用户（POST /api/admin/users）
- [ ] FR-06: 创建手机用户（POST /api/admin/users/phone）
- [ ] FR-07: 修改用户备注（PATCH /api/admin/users/{userId}/remark）
- [ ] FR-08: 修改用户昵称（PATCH /api/admin/users/{userId}/nickname）
- [ ] FR-09: 修改用户状态（PATCH /api/admin/users/{userId}/status）
- [ ] FR-10: 查看用户登录历史（GET /api/admin/users/{userId}/login-history）

## 详细的验收标准

### AC-FR-01: 管理员登录
- **Given** 有效的用户名和密码
- **When** 用户名在 AdminUsernames 白名单中（或白名单为空）
- **Then** 签发 Cookie，返回 200

- **Given** 有效的用户名和密码
- **When** 用户名不在 AdminUsernames 白名单中
- **Then** 返回 403

### AC-FR-05: 创建密码用户
- **Given** 用户名和密码不为空，密码符合策略，用户名不重复
- **When** POST /api/admin/users
- **Then** 创建 Account + PasswordCredential，返回 200

### AC-FR-06: 创建手机用户
- **Given** 手机号不为空且未注册
- **When** POST /api/admin/users/phone
- **Then** 创建 Account + UserLogin，返回 200

### AC-FR-09: 修改用户状态
- **Given** 用户存在
- **When** PATCH /api/admin/users/{userId}/status { isActive: false }
- **Then** 更新 IsActive，记录审计日志

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 所有操作需要 AdminSession 授权 |
| 安全 | 创建用户密码必须符合密码策略 |
| 审计 | 创建、启用/禁用操作记录审计日志 |

## 测试策略

- [当前无测试覆盖]
