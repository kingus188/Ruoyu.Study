# 教师管理 — 约定与规范 (CONVENTIONS)

## 命名约定

- 路由：/api/admin/teachers, /api/admin/teachers/by-user
- 列表响应格式：`{ success: bool, data: TeacherAccount[], total: number, page: number, pageSize: number }`
- 列表查询参数：`keyword?`、`subject?`、`page=1`、`pageSize=20`；pageSize 限制为 1-100
- 变更类响应格式：`{ success: bool, data?: object, message?: string }`

## 日志和安全要求

- 添加/删除教师时记录 Information 日志
- Admin-Key 认证失败不记录详细日志

## 错误消息格式约定

| 场景 | 消息文本 |
|------|----------|
| 手机号格式错误 | "Invalid phone number format" |
| 科目为空 | "At least one subject is required" |
| 科目值越界 | "Invalid subject value: {s} (must be 1-9)" |
| 手机号已存在 | "Phone number is already a teacher account" |
| 用户已是教师 | "User is already a teacher account" |
| 手机号已绑定其他教师 | "Phone number is already bound to another teacher account" |
| 删除不存在的教师 | "Phone/User is not a teacher account" |
