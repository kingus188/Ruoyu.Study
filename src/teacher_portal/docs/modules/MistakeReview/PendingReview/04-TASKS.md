# 待审核列表 — 任务清单 (TASKS)

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "pending-reviews 和 pending-items 接口实现",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "返回待审核列表，按教师科目过滤"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "pending-items 先获取全部数据再内存分页，大数据量时性能差",
    "files": ["backend/Controllers/MistakeController.cs"],
    "acceptance": "改为基于 PendingCount 的服务端分页：使用 PendingCount 计算总数，跳过当前页之前的上传，仅获取当前页范围内上传的条目，收集到足够条目后提前终止"
  }
]
```
