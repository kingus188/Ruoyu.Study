# AdminPortalOpenSubjectConfig — 约定

## 命名约定

- 功能块名：`Portals`
- 功能点名：`AdminPortalOpenSubjectConfig`
- 方向始终标注为 `admin_portal -> student`

## 交互约定

- admin_portal 负责管理员认证和权限
- student 不验证管理员角色

## 日志约定

- 所有写操作记录操作者、目标学生 ID 和操作类型
- 参数校验失败时记录具体字段和值
