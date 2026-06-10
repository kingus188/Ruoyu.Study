# 身份回调 — 任务清单 (TASKS)

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "回调接口实现：根据 userId 返回教师角色",
    "files": ["backend/Controllers/AuthController.cs"],
    "acceptance": "教师用户返回 roles=[\"teacher\"]，非教师返回空"
  }
]
```
