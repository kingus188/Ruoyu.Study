# 教师身份检查 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为已登录用户，我希望检查自己是否具有教师身份，以便决定是否跳转到教师端界面。

补充约束：Teacher Portal 不可用时必须降级，不能阻塞用户操作。

## 功能要求清单

- [ ] FR-01：通过 Teacher Portal HTTP API 检查当前用户是否为教师
- [ ] FR-02：获取教师门户 SSO 配置路径

## 详细的验收标准

### AC-FR-01：检查教师身份

- **Given** 用户已登录，Teacher Portal 可用
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，包含 isTeacher 布尔值

- **Given** Teacher Portal 不可用（超时/连接失败）
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，isTeacher=false

### AC-FR-02：获取教师门户配置

- **Given** 任意请求
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，包含 url（teacher portal 公共访问 URL）与 ssoPath 字段

- **Given** TeacherPortal:PublicUrl 已配置
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** url 字段为该公共 URL，前端据此 POST 表单到教师门户

- **Given** TeacherPortal:PublicUrl 未配置
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** url 字段为空字符串，前端回退到相对路径 `/teacher${ssoPath}`

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | check-teacher 需要认证；teacher-portal-config 允许匿名 |
| 可靠性 | Teacher Portal 故障降级为 isTeacher=false |
| 性能 | HTTP 调用超时 3 秒 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：Teacher Portal 不可用、AdminApiKey 为空
