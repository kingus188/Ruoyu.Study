# AdminPortalStudentManagement — 详细需求规格

## 功能概述

本功能点定义 `admin_portal` 如何通过 `ruoyu.student` 进行学生档案管理、账户绑定和开放学科配置。

## 功能要求

- FR-01：管理员可通过 `CreateStudent` 创建学生，必须提供 name、grade 和至少一个 identity_account_id
- FR-02：管理员可通过 `UpdateStudent` 更新学生姓名、年级和关联账户
- FR-03：管理员可通过 `DeleteStudent` 删除学生
- FR-04：管理员可通过 `ListStudents` 分页查询学生列表，支持按姓名和年级筛选
- FR-05：管理员可通过 `LinkIdentityAccountToStudent` 绑定新账户
- FR-06：管理员可通过 `UnlinkIdentityAccountFromStudent` 解绑账户，但学生至少保留一个关联账户
- FR-07：管理员可通过 `SetStudentOpenSubjects` 批量设置开放学科及有效期
- FR-08：name 必填且不超过 100 字符，grade 不能为 UNSPECIFIED
- FR-09：identity_account_id 必须为合法 GUID 格式
- FR-10：开放学科日期校验：结束日期不能早于开始日期

## 验收标准

- AC-FR-01：创建学生成功后返回完整 `StudentDto`
- AC-FR-02：更新学生时只修改指定字段
- AC-FR-03：删除不存在的学生返回 `success = false`
- AC-FR-04：分页查询正确返回 total_count 和分页数据
- AC-FR-05：解绑最后一个账户时返回失败
- AC-FR-06：无效参数返回 `InvalidArgument`，包含具体错误信息

## 非功能要求

- 安全：只有管理员角色可调用这些接口
- 性能：分页查询应支持合理数据量
- 可观测性：所有写操作应有审计日志
- 兼容性：新增字段追加，不破坏既有字段号
