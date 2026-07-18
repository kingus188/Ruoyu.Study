# 教师身份检查 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为已登录用户，我希望检查自己是否具有教师身份，以便决定是否跳转到教师端界面。

补充约束：Teacher Portal 不可用时必须降级，不能阻塞用户操作。

补充约束（SSO 跳转）：点击"我是教师"按钮后必须直接跳转到 Teacher Portal 并自动登录。生产部署中 user_portal 与 teacher_portal 共用同一域名（如 `https://ry.zhoufan.asia`），通过路径前缀区分（teacher_portal 在 `/teacher/` 下）。因此 `teacher-portal-config` 不需要返回绝对域名，前端基于当前 host 用相对路径 `/teacher${ssoPath}` 构造表单 POST 即可。换域名部署无需改任何配置。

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

- **Given** 任意请求
- **When** 调用 GET /api/auth/teacher-portal-config
- **Then** 返回 200，包含：
  - `url` 字段：固定返回空字符串（前端基于当前 host 用相对路径 `/teacher${ssoPath}` 构造表单 POST，无需配置域名）
  - `ssoPath` 字段：返回 `TeacherPortal:SsoPath` 配置值，缺省为 `/api/auth/sso`

- **Given** 前端拿到空 `url`
- **When** 用户点击"我是教师"按钮
- **Then** 表单 POST 目标为相对路径 `/teacher${ssoPath}`，浏览器基于当前 host 解析为 `${当前origin}/teacher${ssoPath}`（如 `https://ry.zhoufan.asia/teacher/api/auth/sso`）。由于 user_portal 与 teacher_portal 同域同源，localStorage 同源共享，SSO 响应 HTML 写入的 `teacherAuthToken` / `teacherRefreshToken` 可被 teacher_portal 前端读取，随后 `window.location.href = redirectUrl` 跳转到 Teacher Portal 主页（已登录态）

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | check-teacher 需要认证；teacher-portal-config 允许匿名 |
| 可靠性 | Teacher Portal 故障降级为 isTeacher=false |
| 性能 | HTTP 调用超时 3 秒 |
| SSO 跳转 | `url` 固定返回空字符串，前端基于当前 host 用相对路径构造表单 POST，无需配置域名 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：Teacher Portal 不可用、AdminApiKey 为空
- 必须测试的 SSO 路径：`teacher-portal-config` 返回空 `url` 与非空 `ssoPath`
