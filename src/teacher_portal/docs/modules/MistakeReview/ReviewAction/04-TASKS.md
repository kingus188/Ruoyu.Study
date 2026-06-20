# 审核操作 — 任务清单 (TASKS)

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "单条审核接口实现（ReviewItem）",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "确认/驳回流程正常，跨服务调用正确"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "审核测试更新为逐条审核流程，移除批量审核测试",
    "files": ["test/TeacherWebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "测试已更新以匹配当前实现，全部通过"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "审核操作科目权限校验",
    "files": ["backend/Controllers/MistakeController.cs", "test/TeacherWebApi.Tests/MistakeControllerTests.cs"],
    "acceptance": "ReviewItem 在审核前校验教师科目权限，无权限时返回失败"
  },
  {
    "id": "TASK-04",
    "status": "implemented",
    "depends_on": [],
    "action": "移除批量审核功能，前端改为 ReviewDetail 逐条审核",
    "files": ["backend/Controllers/MistakeController.cs", "frontend/src/components/ReviewDetail.vue"],
    "acceptance": "BatchReview 端点已移除，前端通过 ReviewDetail 抽屉逐条审核"
  }
]
```
