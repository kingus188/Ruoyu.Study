# 上传记录管理 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "待处理列表查询接口",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "按状态排序返回待处理记录"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "上传记录列表查询接口（含 category 筛选）",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "支持全部和 pending 两种筛选模式"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "上传记录详情查询接口",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "返回记录详情，不存在时返回错误"
  },
  {
    "id": "TASK-04",
    "status": "implemented",
    "depends_on": [],
    "action": "删除上传记录接口（含 OSS 文件清理）",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "删除记录和 OSS 文件，锁定时返回错误"
  },
  {
    "id": "TASK-05",
    "status": "implemented",
    "depends_on": [],
    "action": "从记录中删除单张图片接口",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "删除图片，最后一张时自动删除记录"
  },
  {
    "id": "TASK-06",
    "status": "implemented",
    "depends_on": [],
    "action": "追加图片到记录接口",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "追加图片，支持重复检测"
  },
  {
    "id": "TASK-07",
    "status": "implemented",
    "depends_on": [],
    "action": "再次提交已退回的上传记录接口",
    "files": ["backend/Controllers/UploadRecordController.cs"],
    "acceptance": "仅 returned 状态允许，调用 ResetUploadRecordStatus 重置为 Pending 并重入分析队列"
  },
  {
    "id": "TASK-08",
    "status": "implemented",
    "depends_on": [],
    "action": "详情页再次提交按钮",
    "files": ["frontend/src/components/RecordDetail.vue", "frontend/src/components/RecordList.vue"],
    "acceptance": "returned 状态显示再次提交按钮，点击调用后端接口并刷新列表"
  },
  {
    "id": "TASK-09",
    "status": "implemented",
    "depends_on": [],
    "action": "补充 UploadRecordController 单元测试",
    "files": ["test/WebApi.Tests/UploadRecordControllerTests.cs"],
    "acceptance": "覆盖所有 7 个接口（含 resubmit）的核心路径和错误路径"
  }
]
```
