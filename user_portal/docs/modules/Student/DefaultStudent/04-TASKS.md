# 设置默认学生 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "设置默认学生接口",
    "files": ["backend/Controllers/StudentController.cs"],
    "acceptance": "认证用户设置默认学生，返回成功/失败"
  },
  {
    "id": "TASK-02",
    "status": "todo",
    "depends_on": [],
    "action": "补充 StudentController 单元测试",
    "files": ["test/WebApi.Tests/StudentControllerTests.cs"],
    "acceptance": "覆盖设置成功、studentId 为空、未认证、gRPC 失败等场景"
  }
]
```
