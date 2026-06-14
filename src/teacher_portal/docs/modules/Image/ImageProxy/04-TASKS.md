# 图片代理 — 任务清单 (TASKS)

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "图片代理 — gRPC GetPresignedUrl + 302 重定向实现",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "GET /api/image 返回 302 重定向到预签名 URL"
  }
]
```
