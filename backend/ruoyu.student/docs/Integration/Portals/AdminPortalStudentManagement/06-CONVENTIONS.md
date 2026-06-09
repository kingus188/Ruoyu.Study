# AdminPortalStudentManagement — 约定

## 命名约定

- 功能块名：`Portals`
- 功能点名：`AdminPortalStudentManagement`
- 方向始终标注为 `admin_portal -> student`

## 交互约定

- admin_portal 负责管理员认证和权限
- student 不验证管理员角色
- 管理员展示用户名需从 Identity 获取，不归 student

## 日志约定

- 所有写操作记录操作者、目标学生 ID 和操作类型
- 不记录 Identity 账户的密码等敏感信息
- 参数校验失败时记录具体字段和值
