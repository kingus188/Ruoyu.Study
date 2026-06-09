# IdentityAccountMapping — 详细需求规格

## 功能概述

本功能点定义 `ruoyu.student` 如何管理 Identity 账户与学生之间的映射关系。这是逻辑集成而非 API 调用——student 不主动调用 Identity 服务，而是通过保存 `identity_account_id` 建立引用。

## 功能要求

- FR-01：`GetStudentsByIdentityAccountId` 必须根据账户 ID 返回所有关联学生的完整 `StudentDto` 列表
- FR-02：`GetIdentityAccountsByStudentId` 必须根据学生 ID 返回所有关联账户的 ID 列表
- FR-03：`LinkIdentityAccountToStudent` 必须建立账户与学生的绑定关系，同一对关系不可重复绑定
- FR-04：`UnlinkIdentityAccountFromStudent` 必须解除绑定，但学生至少保留一个关联账户
- FR-05：`SetDefaultStudent` 必须在指定账户-学生映射存在时设置默认标记
- FR-06：所有 `identity_account_id` 参数必须为合法 GUID 格式，否则返回 `InvalidArgument`
- FR-07：所有 `student_id` 参数必须为合法 GUID 格式，否则返回 `InvalidArgument`
- FR-08：student 不验证 Identity 账户是否真实存在，由上游 portal 或 Identity 保证

## 验收标准

- AC-FR-01：有效账户 ID 返回关联学生列表（可能为空）
- AC-FR-02：有效学生 ID 返回关联账户 ID 列表
- AC-FR-03：绑定成功后，查询可返回新绑定关系
- AC-FR-04：解绑最后一个账户返回 `success = false`
- AC-FR-05：设置默认学生后，该学生的 `is_default = true`
- AC-FR-06：无效 GUID 格式返回 `InvalidArgument`
- AC-FR-07：映射不存在时返回 `success = false`

## 非功能要求

- 安全：student 不暴露用户密码和认证信息
- 性能：映射查询应在合理时间内返回
- 可观测性：日志应包含 account_id 和 student_id
- 兼容性：映射关系是 student 的核心数据，变更需谨慎
