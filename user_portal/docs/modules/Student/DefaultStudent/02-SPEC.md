# 设置默认学生 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为学生用户，我希望设置默认学生身份，以便系统自动选择我的常用身份进行操作。

## 功能要求清单

- [ ] FR-01：设置指定学生为当前用户的默认身份

## 详细的验收标准

### AC-FR-01：设置默认学生

- **Given** 用户已认证，studentId 非空，Student Service 返回成功
- **When** 调用 POST /api/student/set-default
- **Then** 返回 200，success=true，"设置成功"

- **Given** studentId 为空
- **When** 调用 POST /api/student/set-default
- **Then** 返回 400，"缺少学生ID"

- **Given** 用户未认证
- **When** 调用 POST /api/student/set-default
- **Then** 返回 401

- **Given** Student Service 返回失败
- **When** 调用 POST /api/student/set-default
- **Then** 返回 200，success=false，包含错误信息

- **Given** Student Service 不可用（RpcException）
- **When** 调用 POST /api/student/set-default
- **Then** 返回 502

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 需要认证，从 JWT 提取 userId 作为 identityAccountId |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- **当前无测试覆盖**：StudentControllerTests.cs 不存在
