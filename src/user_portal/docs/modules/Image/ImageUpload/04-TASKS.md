# 图片上传 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "图片片段上传通过 gRPC StageImage 暂存",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "通过 gRPC StageImage 上传文件到 staging 区域，返回 partId"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": ["TASK-01"],
    "action": "提交图片上传（调用 Student Service gRPC）",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "提交 staging 路径，返回上传记录 ID 和重复信息"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "图片查重接口",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "按哈希检查图片是否已存在"
  },
  {
    "id": "TASK-04",
    "status": "implemented",
    "depends_on": ["TASK-02"],
    "action": "gRPC 失败时记录日志",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "gRPC 调用失败时返回 502，staging 文件由后端服务生命周期管理"
  }
]
```
