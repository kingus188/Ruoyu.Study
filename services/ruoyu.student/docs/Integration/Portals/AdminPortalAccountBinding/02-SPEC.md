# AdminPortalAccountBinding — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 进行 Identity 账户与学生的绑定和解绑。

## 功能要求

- FR-01：管理员可通过 `LinkIdentityAccountToStudent` 绑定新账户到学生
- FR-02：管理员可通过 `UnlinkIdentityAccountFromStudent` 解绑账户，但学生至少保留一个关联账户
- FR-03：identity_account_id 必须为合法 GUID 格式
- FR-04：重复绑定同一账户到同一学生应幂等返回成功

## 验收标准

- AC-FR-01：绑定成功后学生关联列表包含新账户
- AC-FR-02：解绑最后一个账户时返回 `success = false`
- AC-FR-03：无效参数返回 `InvalidArgument`，包含具体错误信息

## 非功能要求

- 安全：只有管理员角色可调用这些接口
- 可观测性：绑定/解绑操作应有审计日志
- 兼容性：新增字段追加，不破坏既有字段号
