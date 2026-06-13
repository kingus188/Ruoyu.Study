# 图片查看与缩略图 — 任务清单 (TASKS)

> 本功能已实现完成，无待办任务。以下为代码评审清单。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "图片查看接口（从 OSS 下载并返回）",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "有效路径返回图片，不存在返回 404，非法路径返回 400"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": [],
    "action": "缩略图生成服务（ImageSharp + MemoryCache）",
    "files": ["backend/Services/ThumbnailService.cs"],
    "acceptance": "按尺寸生成缩略图，缓存 2 小时"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": ["TASK-01"],
    "action": "路径安全校验和 HTTP 缓存头",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "禁止路径遍历，设置 Cache-Control 和 X-Content-Type-Options"
  }
]
```
