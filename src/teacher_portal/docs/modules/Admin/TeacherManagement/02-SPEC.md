# 教师管理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：通过手机号添加教师（含科目列表）
- [ ] FR-02：通过用户ID添加教师（含科目列表和可选手机号）
- [ ] FR-03：通过手机号删除教师（级联删除科目）
- [ ] FR-04：通过用户ID删除教师（级联删除科目）
- [ ] FR-05：按关键词/学科分页获取教师列表
- [ ] FR-06：输入验证（手机号格式、科目范围、至少一个科目）

## 详细的验收标准

### AC-FR-01：通过手机号添加
- Given 手机号 "13800138000"，科目 [1,2]，JWT 合法且具备 `admin` 角色
- When 调用 POST /api/admin/teachers
- Then 返回 success=true，data 包含教师信息

### AC-FR-01-Duplicate：重复手机号
- Given 手机号已存在
- When 调用 POST /api/admin/teachers
- Then 返回 success=false，message="Phone number is already a teacher account"

### AC-FR-02：通过用户ID添加
- Given userId "user-123"，科目 [1]，JWT 合法且具备 `admin` 角色
- When 调用 POST /api/admin/teachers/by-user
- Then 返回 success=true

### AC-FR-02-LinkPhone：自动绑定手机号
- Given userId "user-123"，phone "13800138000"，该手机号已存在但未绑定 userId
- When 调用 POST /api/admin/teachers/by-user
- Then 返回 success=true，message="Linked existing phone record to userId"

### AC-FR-03-04：删除教师
- Given 教师存在
- When 调用 DELETE 接口
- Then 返回 success=true，关联科目被级联删除

### AC-FR-05：数据库分页查询

- Given 数据库中存在多条教师记录
- When 调用 `GET /api/admin/teachers?keyword=zhang&subject=2&page=2&pageSize=20`
- Then 在数据库查询中按 userId、phone、username 和 subject 过滤，并按创建时间倒序执行 Count、Skip、Take
- And 返回 `{ success, data, total, page, pageSize }`，其中 data 只包含当前页
- And page 小于 1 时归一为 1，pageSize 限制在 1-100

## 测试策略

- Controller 单元测试覆盖参数归一化、分页响应元数据和数据库服务调用
- 数据库服务测试覆盖关键词/学科过滤、总数统计和第二页边界
