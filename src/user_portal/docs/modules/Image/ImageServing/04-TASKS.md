# 图片查看 — 任务清单 (TASKS)

> OSS 重构后，图片查看从"OSS 下载+缩略图生成"改为"gRPC 预签名 URL + 302 重定向"。

```json
[
  {
    "id": "TASK-01",
    "status": "implemented",
    "depends_on": [],
    "action": "图片查看接口改为 gRPC GetPresignedUrl + 302 重定向",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "有效路径返回 302 重定向，非法路径返回 400，gRPC 失败返回 502"
  },
  {
    "id": "TASK-02",
    "status": "implemented",
    "depends_on": ["TASK-01"],
    "action": "路径前缀路由（mistakes/ → Mistake gRPC，其他 → Student gRPC）",
    "files": ["backend/Controllers/ImageController.cs"],
    "acceptance": "根据路径前缀正确路由到对应 gRPC 服务"
  },
  {
    "id": "TASK-03",
    "status": "implemented",
    "depends_on": [],
    "action": "移除 ThumbnailService 和 IOssService 依赖",
    "files": ["backend/Services/ThumbnailService.cs", "backend/Program.cs"],
    "acceptance": "代码中无 IOssService/ThumbnailService/ImageSharp 引用"
  }
]
```
