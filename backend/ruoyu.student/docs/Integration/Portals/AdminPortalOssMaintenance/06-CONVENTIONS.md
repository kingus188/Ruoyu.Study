# AdminPortalOssMaintenance — 约定

## 命名约定

- 功能块名：`Portals`
- 功能点名：`AdminPortalOssMaintenance`
- 方向始终标注为 `admin_portal -> student`

## 交互约定

- admin_portal 负责管理员认证和权限
- student 不验证管理员角色
- uploads bucket 受保护

## 日志约定

- 所有写操作记录操作者、目标对象路径和操作类型
- OSS 操作失败时记录详细错误信息
