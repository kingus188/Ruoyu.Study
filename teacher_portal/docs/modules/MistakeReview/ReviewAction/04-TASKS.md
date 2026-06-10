# 审核操作 — 任务清单 (TASKS)

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "单条审核和批量审核接口实现",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "确认/驳回流程正常，跨服务调用正确"
  },
  {
    "id": "TASK-02",
    "status": "to_fix",
    "depends_on": [],
    "action": "部分批量审核测试被 Skip，标注 'Needs update for per-item review flow'",
    "files": ["test/TeacherWebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "更新测试以匹配当前实现，移除 Skip 标记"
  }
]
```
