# 教师身份检查 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "教师身份检查接口（HTTP 调用 Teacher Portal）",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "Teacher Portal 可用时返回 isTeacher 布尔值；不可用时降级为 false"
  },
  {
    "id": "TASK-02",
    "status": "to_review",
    "depends_on": [],
    "action": "评估是否需要将 HttpClient 替换为 IHttpClientFactory",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "确认是否需要连接池优化，如需要则实施"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "教师门户配置接口",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "返回 ssoPath 配置值"
  }
]
```
