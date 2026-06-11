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
    "status": "implemented",
    "depends_on": [],
    "action": "部分批量审核测试被 Skip，标注 'Needs update for per-item review flow'",
    "files": ["test/TeacherWebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "测试已更新以匹配当前实现，Skip 标记已移除，全部通过"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "审核操作缺少科目权限校验，任何教师可审核任何科目",
    "files": ["backend/Controllers/MistakeController.cs", "test/TeacherWebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "ReviewItem 和 BatchReview 在审核前校验教师科目权限，无权限时返回失败；新增 7 个权限校验测试全部通过"
  }
]
```
