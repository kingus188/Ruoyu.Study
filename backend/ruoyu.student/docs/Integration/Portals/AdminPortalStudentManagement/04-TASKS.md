# AdminPortalStudentManagement — 任务拆解

## 开发任务

- [ ] 确认 admin_portal 的学生管理页面调用了哪些 student 接口
- [ ] 核对 `CreateStudent` 的参数校验规则
- [ ] 核对 `UnlinkIdentityAccountFromStudent` 的最少账户保护逻辑
- [ ] 核对 `SetStudentOpenSubjects` 的日期校验
- [ ] 核对分页查询的默认值和上限

## 文档任务

- [ ] 保持本功能点与 `SystemContext.md` 的 admin_portal 定位一致
- [ ] 保持本功能点与 `DataOwnership.md` 的数据归属描述一致

## 验证任务

- [ ] 验证创建学生成功和参数校验失败
- [ ] 验证账户绑定和解绑
- [ ] 验证解绑最后一个账户被拒绝
- [ ] 验证开放学科设置和日期校验
