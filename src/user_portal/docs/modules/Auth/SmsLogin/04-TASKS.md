# 短信登录 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "短信验证码发送接口（格式校验）",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "11位手机号返回成功，非11位返回400"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "SMS 登录认证（调用 Identity Service HTTP POST /api/auth/token，grant_type=sms）",
    "files": ["backend/Controllers/AuthController.cs", "backend/Program.cs", "backend/WebApi/WebApi.csproj", "backend/WebApi/Models/AuthModels.cs"],
    "acceptance": "登录成功返回 Token 和用户信息；Identity 不可用（HttpRequestException / 非 2xx）返回 502"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": ["TASK-02"],
    "action": "登录后查询关联学生列表（含降级处理）",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "Student Service 可用时返回学生列表；不可用时 hasStudent=false"
  },
  {
    "id": "TASK-04",
    "status": "implemented",
    "depends_on": [],
    "action": "获取当前用户信息 /me 接口",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "有效 Token 返回用户信息；无 Token 返回 401"
  }
]
```
