# 错题管理 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "错题列表查询接口（含分页和筛选）",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "返回 Confirmed 状态的错题分页列表"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "错题详情查询接口",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "返回错题完整信息，不存在时返回错误"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "错题删除接口（含状态检查）",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "未确认可删除，已确认不可删除"
  },
  {
    "id": "TASK-04",
    "status": "todo",
    "depends_on": [],
    "action": "补充 MistakeController 单元测试",
    "files": ["test/WebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "覆盖列表查询、详情查询、删除（含状态检查）的核心路径和错误路径"
  }
]
```
