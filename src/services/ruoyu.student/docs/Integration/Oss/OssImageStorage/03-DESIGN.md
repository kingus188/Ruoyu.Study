# OssImageStorage — 设计说明

## 目录位置

```text
src/services/ruoyu.student/docs/Integration/Oss/OssImageStorage/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`ruoyu.student`（内部使用）、BFF 层（通过 gRPC 代理）
- 被调用方：OSS / SeaweedFS
- 协议/方式：`IOssService`（S3 兼容 API 或本地文件系统）
- 配置：appsettings.json Oss 节

## 推荐实现边界

- `IOssService` 负责抽象 OSS 操作
- `S3OssService` 负责生产环境的 S3 兼容操作
- `LocalFileOssService` 负责开发环境的本地文件操作
- student 不关心 OSS 底层实现细节
- BFF 层通过 gRPC 接口（StageImage/GetPresignedUrl/MigrateImagesToMistake）代理 OSS 操作

## 数据流

1. 上传图片：portal 通过 StageImage gRPC -> student 写 staging -> 保存到 uploads bucket 最终路径 -> 清理 staging
2. 图片读取：portal 通过 GetPresignedUrl gRPC -> student 生成预签名 URL -> portal 302 重定向
3. VL 分析：student 从 OSS 下载图片 -> 压缩 -> 发送给 VL Provider
4. 审核迁移：mistake 通过 MigrateImagesToMistake gRPC -> student CopyObject + DeleteObject
5. 审核清理：mistake 回调 -> student 删除已消费图片 -> OSS 删除文件
6. 定期清理：FingerprintCleanupWorker -> 删除过期记录 -> 删除关联 OSS 文件
7. 管理员维护：列出对象 -> 对比已注册路径 -> 删除僵尸文件

## gRPC 代理接口

### StageImage

```
BFF (upload-part) → StudentLearningGrpcService.StageImage(partId, imageData, contentType)
  → IOssService.UploadAsync(imageData, "upload.jpg", contentType, OssBucket.Uploads, $"staging/{partId}")
  → 返回 { staging_path }
```

### GetPresignedUrl

```
BFF (get-image) → StudentLearningGrpcService.GetPresignedUrl(objectPath, expirySeconds, size)
  → IOssService.ObjectExistsAsync(objectPath)
  → IOssService.GeneratePresignedUrlAsync(objectPath, expirySeconds)
  → 返回 { url }
```

### MigrateImagesToMistake

```
Mistake (review) → StudentLearningGrpcService.MigrateImagesToMistake(sourcePaths)
  → 遍历 sourcePaths:
    → newPath = "mistakes" + sourcePath.Substring("uploads".Length)
    → IOssService.CopyObjectAsync(sourcePath, newPath)
    → IOssService.DeleteAsync(sourcePath)
  → 返回 { results: [{ source_path, new_path, success }] }
```

## 错误处理

- OSS 上传失败：上传记录创建失败，返回错误
- OSS 下载失败：VL 分析失败，记录标记为 Failed
- OSS 删除失败：记录错误日志，保留补偿能力
- staging 清理失败：不影响主流程
- GetPresignedUrl 对象不存在：返回 gRPC NOT_FOUND
- MigrateImagesToMistake 单文件失败：记录错误，继续处理其他文件

## 边界决策

- OSS 只保存对象，不是业务真相来源
- 业务记录和指纹归 student 数据库
- 清 OSS 文件不能替代清业务记录，反之亦然
- `DeleteOssObject` 当前未做 bucket 级保护，uploads bucket 的对象也可被删除
- `MoveOssObject` 不允许目标 bucket 为 Uploads
- BFF 层不持有 OSS 凭证，所有 OSS 操作通过 Student 服务 gRPC 代理
- Mistake 服务不直接操作 OSS，通过 MigrateImagesToMistake gRPC 代理
