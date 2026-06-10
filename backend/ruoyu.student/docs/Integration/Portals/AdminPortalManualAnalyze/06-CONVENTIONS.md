# AdminPortalManualAnalyze — 约定

## 命名约定

- 功能块名：`Portals`
- 功能点名：`AdminPortalManualAnalyze`
- 方向始终标注为 `admin_portal -> student`

## 交互约定

- admin_portal 负责管理员认证和权限
- student 不验证管理员角色
- 手动分析仅限调试用途

## 日志约定

- 手动分析操作记录操作者、目标记录 ID
- VL 分析结果记录到日志
