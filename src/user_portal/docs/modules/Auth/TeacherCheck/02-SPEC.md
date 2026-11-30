# 教师身份检查 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为已登录用户，我希望检查自己是否具有教师身份，以便决定是否跳转到教师端界面。

补充约束：Teacher Portal 不可用时必须降级，不能阻塞用户操作。

跳转到 Teacher Portal 由共享 `portalSwitch.ts` 完成，见[同域连续切换契约](../../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)；原 `GET /api/auth/teacher-portal-config` 已于 2026-11-30 移除。

## 功能要求清单

- [ ] FR-01：通过 Teacher Portal HTTP API 检查当前用户是否为教师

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

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | check-teacher 需要认证 |
| 可靠性 | Teacher Portal 故障降级为 isTeacher=false |
| 性能 | HTTP 调用超时 3 秒 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须测试的错误路径：Teacher Portal 不可用、AdminApiKey 为空
