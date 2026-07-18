# 教师身份检查 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为已登录用户，我希望检查自己是否具有教师身份，以便决定是否跳转到教师端界面。

补充约束：Teacher Portal 不可用时必须降级，不能阻塞用户操作。

补充约束（SSO 跳转）：点击"我是教师"按钮后必须直接跨源跳转到 Teacher Portal 并自动登录。SSO 响应 HTML 中的 `localStorage.setItem` 必须在 Teacher Portal 的源（origin）下执行，否则写入的 token 无法被 Teacher Portal 前端读取，导致跳转后仍要求重新登录。因此 `teacher-portal-config` 必须返回 Teacher Portal 的**公开**绝对 URL（`url` 字段非空，来自 `TeacherPortal:PublicUrl` 配置），让前端构造跨源表单 POST，使浏览器实际导航到 Teacher Portal 源。

注意：`TeacherPortal:Url`（内部 URL，如 `http://ruoyu-teacher-portal-api:5004`）用于 user_portal 后端 → teacher_portal 后端的服务间 HTTP 调用（如 `CheckTeacher`），不能直接返回给前端——浏览器无法解析 docker 网络主机名。`TeacherPortal:PublicUrl`（公开 URL，如 `https://ry.zhoufan.asia`）专门用于返回给前端构造跨源 SSO 表单 POST。

## 功能要求清单

- [ ] FR-01：通过 Teacher Portal HTTP API 检查当前用户是否为教师
- [ ] FR-02：获取教师门户 SSO 配置（含绝对 URL 与 SSO 路径）

## 详细的验收标准

### AC-FR-01：检查教师身份

- **Given** 用户已登录，AdminApiKey 已配置，Teacher Portal 可用
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，包含 isTeacher 布尔值

- **Given** Teacher Portal 不可用（超时/连接失败）
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，isTeacher=false

- **Given** AdminApiKey 未配置
- **When** 调用 GET /api/auth/check-teacher
- **Then** 返回 200，isTeacher=false

### AC-FR-02：获取教师门户配置

- **Given** 任意请求，且 `TeacherPortal:PublicUrl` 配置非空
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，包含：
  - `url` 字段：返回 `TeacherPortal:PublicUrl` 配置的原值（公开绝对 URL，如 `https://ry.zhoufan.asia`），不得硬编码为空字符串，也不得返回 `TeacherPortal:Url`（内部 docker URL）
  - `ssoPath` 字段：返回 `TeacherPortal:SsoPath` 配置值，缺省为 `/api/auth/sso`

- **Given** 任意请求，且 `TeacherPortal:PublicUrl` 配置为空或未设置
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，`url` 字段为空字符串（前端将退化为相对路径模式，仅适用于开发环境 vite 代理；生产环境必须配置 `TeacherPortal:PublicUrl`）

- **Given** 前端拿到非空 `url`
- **When** 用户点击"我是教师"按钮
- **Then** 表单 POST 目标为 `${url}${ssoPath}`（绝对跨源 URL），浏览器实际导航到 Teacher Portal 源；SSO 响应 HTML 在 Teacher Portal 源下执行 `localStorage.setItem`，写入 `teacherAuthToken` / `teacherRefreshToken` 等 key，随后 `window.location.href = redirectUrl` 跳转到 Teacher Portal 主页（已登录态）

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | check-teacher 需要认证；teacher-portal-config 允许匿名 |
| 可靠性 | Teacher Portal 故障降级为 isTeacher=false |
| 性能 | HTTP 调用超时 3 秒 |
| 跨源 SSO | `url` 字段必须返回 `TeacherPortal:PublicUrl` 配置的原值，确保表单 POST 为跨源导航；禁止硬编码 `url = ""`，禁止返回内部 URL `TeacherPortal:Url` |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：Teacher Portal 不可用、AdminApiKey 为空
- 必须测试的 SSO 路径：`teacher-portal-config` 在 `TeacherPortal:PublicUrl` 配置非空时返回非空 `url`；配置为空时返回空 `url`
