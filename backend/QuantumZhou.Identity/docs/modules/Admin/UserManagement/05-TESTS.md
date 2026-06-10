# 用户管理 — 测试计划 (TESTS)

测试工具：xUnit + Moq
现有测试文件：当前无 AdminController 专项测试

## 单元测试 — Given-When-Then 格式

### UT-01 管理员登录成功

- **Given** 有效的用户名密码，用户名在白名单中
- **When** POST /api/admin/session/login
- **Then** 返回 200，设置 Cookie

### UT-02 管理员登录白名单拒绝

- **Given** 有效的用户名密码，用户名不在白名单中
- **When** POST /api/admin/session/login
- **Then** 返回 403

### UT-03 创建密码用户

- **Given** 用户名不重复，密码符合策略
- **When** POST /api/admin/users
- **Then** 返回 200，创建 Account + PasswordCredential

### UT-04 创建手机用户

- **Given** 手机号未注册
- **When** POST /api/admin/users/phone
- **Then** 返回 200，创建 Account + UserLogin

## 遗漏的测试场景

- 当前无 AdminController 的单元测试 [待补充]
