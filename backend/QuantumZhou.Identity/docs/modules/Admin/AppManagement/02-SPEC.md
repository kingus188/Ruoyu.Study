# 应用注册管理 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为系统管理员，我希望管理业务系统注册信息，以便控制接入身份认证服务的业务系统。

## 功能要求清单

- [ ] FR-01: 查询应用列表（GET /api/admin/apps）
- [ ] FR-02: 创建应用（POST /api/admin/apps）
- [ ] FR-03: 更新回调配置（PUT /api/admin/apps/{appId}/callback）
- [ ] FR-04: 删除应用（DELETE /api/admin/apps/{appId}）
- [ ] FR-05: 重置 AppSecret（POST /api/admin/apps/{appId}/reset-secret）
- [ ] FR-06: 吊销刷新令牌（POST /api/admin/tokens/revoke）
- [ ] FR-07: 查看审计日志（GET /api/admin/audit-logs）

## 详细的验收标准

### AC-FR-02: 创建应用
- **Given** AppName 不为空
- **When** POST /api/admin/apps
- **Then** 生成 AppId + AppSecret，返回明文 AppSecret

### AC-FR-05: 重置 AppSecret
- **Given** AppId 存在
- **When** POST /api/admin/apps/{appId}/reset-secret
- **Then** 生成新 AppSecret，旧密钥失效，记录审计日志

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | AppSecret 使用 BCrypt 哈希存储 |
| 审计 | 删除应用、重置密钥操作记录审计日志 |

## 测试策略

- [当前无测试覆盖]
