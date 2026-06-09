# TeacherPortalStudentContext — 任务拆解

## 开发任务

- [ ] 确认 teacher_portal 登录后是否统一调用 `GetStudentsByIdentityAccountId`
- [ ] 确认教师权限控制是在 portal 层还是 student 层
- [ ] 核对 `GetStudent` 返回字段是否满足审核场景需求
- [ ] 核对开放学科查询是否在审核链路中被正确使用

## 文档任务

- [ ] 保持本功能点与 `SystemContext.md` 的 teacher_portal 定位一致
- [ ] 保持本功能点与 `KeyFlows.md` 的审核回清时序一致

## 验证任务

- [ ] 验证教师登录后获取学生列表
- [ ] 验证获取特定学生详情
- [ ] 验证学生不存在时返回 NotFound
