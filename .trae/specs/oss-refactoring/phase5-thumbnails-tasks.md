# Tasks — 阶段5：缩略图支持

- [x] Task 5.1: 更新文档 — Student/Mistake 缩略图设计
  - [x] 更新 Student 服务 docs：记录 GetPresignedUrl 缩略图生成逻辑、尺寸映射、缓存路径规则
  - [x] 更新 Mistake 服务 docs：记录 GetPresignedUrl 缩略图生成逻辑
  - [x] 更新 oss-refactoring checklist：标记文档更新完成

- [x] Task 5.2: Mistake proto 新增 size 字段
  - [x] `mistake.proto`：`GetPresignedUrlRequest` 新增 `string size = 3`
  - [x] 验证：Mistake 服务构建通过

- [x] Task 5.3: Student GetPresignedUrl 实现缩略图逻辑
  - [x] 在 `StudentLearningServiceImpl.GetPresignedUrl` 中处理 `request.Size`
  - [x] size 为空或 "full"：直接返回原图预签名 URL
  - [x] size 为其他值：检查 `thumbnails/` 下缓存 → 无缓存则下载原图 → 用 SixLabors.ImageSharp 缩放 → 上传缓存 → 返回预签名 URL
  - [x] 缩略图生成失败时降级返回原图 URL
  - [x] 验证：Student 服务构建通过

- [x] Task 5.4: Mistake GetPresignedUrl 实现缩略图逻辑
  - [x] 在 `MistakeServiceImpl.GetPresignedUrl` 中处理 `request.Size`
  - [x] 同 Task 5.3 的逻辑
  - [x] 验证：Mistake 服务构建通过

- [x] Task 5.5: User Portal ImageController 传递 size 给 Mistake gRPC
  - [x] 修改 `ImageController.GetImage`：将 `sizeStr` 传入 Mistake `GetPresignedUrlRequest.Size`
  - [x] 验证：User Portal 构建通过

- [x] Task 5.6: 补充 UT
  - [x] Student `GetPresignedUrl` UT：原图请求、缩略图缓存命中、缩略图首次生成、生成失败降级
  - [x] Mistake `GetPresignedUrl` UT：同上
  - [x] 验证：所有 UT 通过

- [x] Task 5.7: 验证阶段5
  - [x] `dotnet test` Student 服务全部 UT 通过
  - [x] `dotnet test` Mistake 服务全部 UT 通过
  - [x] 缩略图首次生成后缓存命中

# Task Dependencies
- Task 5.1 无依赖（文档先行）
- Task 5.2 无依赖（proto 变更独立）
- Task 5.3 依赖 Task 5.1（文档先改）
- Task 5.4 依赖 Task 5.1 + 5.2（文档先改 + proto 先更新）
- Task 5.5 依赖 Task 5.2（Mistake proto 需要先有 size 字段）
- Task 5.6 依赖 Task 5.3 + 5.4
- Task 5.7 依赖 Task 5.6
