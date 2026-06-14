# Tasks

## 阶段 1：ruoyu.common 基础设施

- [x] Task 1.1: OssBucket 枚举扩展
  - [x] 在 `S3OssService.cs` 中 `OssBucket` 枚举新增 `Documents`、`Vocabulary`
  - [x] 更新 `GenerateObjectPath` 和 `ListObjectsWithBucketAsync` 中的 switch 表达式
  - [x] 验证：编译通过

- [x] Task 1.2: 新增 ThumbnailHelper
  - [x] 创建 `ruoyu.common/src/Ruoyu.Study.Common/Oss/ThumbnailHelper.cs`
  - [x] 实现 `GetThumbnailPath(objectPath, size)` — 同目录 + `_size` 后缀 + `.jpg`
  - [x] 实现 `GetAllThumbnailPaths(objectPath)` — 返回 thumbnail/small/medium 三个路径
  - [x] 实现 `IsThumbnailPath(objectPath)` — 判断路径是否是缩略图（匹配 `_{size}.jpg` 模式）
  - [x] 实现 `GenerateThumbnailAsync` — 下载原图→缩放→上传缩略图→返回路径
  - [x] 实现 `GetOrGenerateThumbnailAsync` — 检查缓存→生成→返回预签名 URL
  - [x] 实现 `DeleteWithThumbnailsAsync` — 删原图 + 所有尺寸缩略图
  - [x] 补充 UT：路径推导、生成、缓存命中、删除、降级、IsThumbnailPath 等场景

- [x] Task 1.3: S3OssService.DeleteAsync 自动清理缩略图
  - [x] 修改 `S3OssService.DeleteAsync`：删除前判断是否为原图（非缩略图路径），若是原图则先删除所有关联缩略图
  - [x] 使用 `ThumbnailHelper.IsThumbnailPath` 判断是否为缩略图路径，缩略图路径直接删除不递归
  - [x] 使用 `ThumbnailHelper.GetAllThumbnailPaths` 获取关联缩略图路径
  - [x] 补充 UT：删原图自动删缩略图、删缩略图不递归、原图无缩略图时正常删除

- [x] Task 1.4: 新增路径前缀校验
  - [x] 创建 `ruoyu.common/src/Ruoyu.Study.Common/Oss/PathPrefixValidator.cs`
  - [x] 实现 `ValidateWritePath(string path, string[] allowedPrefixes)` — 校验路径是否在允许前缀内
  - [x] 在 `S3OssService` 的 Upload/Delete/Copy 操作前加入校验（通过 DI 注入允许前缀）
  - [x] 补充 UT：合法路径、非法路径、边界情况

- [x] Task 1.5: 验证阶段 1
  - [x] `dotnet test` ruoyu.common 全部 UT 通过
  - [x] 编译通过

## 阶段 2：Student 服务缩略图路径迁移

- [x] Task 2.1: Student GetPresignedUrl 改用 ThumbnailHelper
  - [x] 修改 `StudentLearningServiceImpl.GetPresignedUrl`：替换 `GetThumbnailPath` 为 `ThumbnailHelper.GetThumbnailPath`
  - [x] 替换缩略图生成逻辑为 `ThumbnailHelper.GetOrGenerateThumbnailAsync`
  - [x] 删除 `StudentLearningServiceImpl` 中的 `GetThumbnailPath` 私有方法
  - [x] 补充 UT：新路径规则下的缩略图生成和缓存

- [x] Task 2.2: Student 删原图时缩略图自动清理
  - [x] `RemoveImagesFromRecord` 中删除图片的代码无需改动（`IOssService.DeleteAsync` 已自动清理缩略图）
  - [x] `MigrateImagesToMistake` 中删除源图的代码无需改动（同上）
  - [x] 验证：确认现有删除逻辑通过 `IOssService.DeleteAsync` 调用，缩略图会自动被清理

- [x] Task 2.3: Student 配置路径前缀校验
  - [x] `Program.cs` 中注册 `IOssService` 时配置允许前缀：`uploads/`、`mistakes/`
  - [x] 验证：编译通过

- [x] Task 2.4: Student 启动时清理旧路径缩略图
  - [x] 在 `Program.cs` 中新增启动清理逻辑
  - [x] 扫描 `uploads/thumbnails/` 前缀下所有对象并删除
  - [x] 记录清理日志（清理文件数、总大小）
  - [x] 标注注释：此逻辑为一次性迁移清理，后续版本可删除
  - [x] 补充 UT：有旧缩略图时清理、无旧缩略图时跳过

- [x] Task 2.5: 验证阶段 2
  - [x] `dotnet test` Student 服务全部 UT 通过（123 通过）
  - [x] 缩略图路径符合新规则（同目录 + `_size` 后缀）

## 阶段 3：Mistake 服务直连 OSS

- [x] Task 3.1: Mistake 恢复 IOssService 依赖
  - [x] `MistakeServiceImpl` 构造函数新增 `IOssService` 参数
  - [x] `Program.cs` 注册 `IOssService`/`S3OssService`，配置允许前缀 `mistakes/`
  - [x] `start.sh` 恢复 OSS 环境变量传递
  - [x] `appsettings.json` 已有 `Oss` 配置节

- [x] Task 3.2: Mistake GetPresignedUrl 改为直连 OSS
  - [x] 修改 `MistakeServiceImpl.GetPresignedUrl`：去除代理到 Student 的逻辑，改为直接调用 `IOssService`
  - [x] 使用 `ThumbnailHelper.GetOrGenerateThumbnailAsync` 处理缩略图
  - [x] 补充 UT：直连生成预签名 URL、缩略图生成、降级等场景

- [x] Task 3.3: Mistake 删原图时缩略图自动清理
  - [x] 审核驳回删除 MistakeItem 时，如果需要清理 OSS 图片，调用 `IOssService.DeleteAsync`（自动清理缩略图）
  - [x] 补充 UT

- [x] Task 3.4: Mistake 配置路径前缀校验
  - [x] `Program.cs` 中注册 `IOssService` 时配置允许前缀：`mistakes/`
  - [x] 验证：编译通过

- [x] Task 3.5: 验证阶段 3
  - [x] `dotnet test` Mistake 服务全部 UT 通过（70 通过）
  - [x] Mistake `GetPresignedUrl` 不再调用 Student gRPC（grep 验证无 `_studentClient.GetPresignedUrlAsync`）
  - [x] Mistake 缩略图存储在 `mistakes/` 路径下（同目录规则）

## 阶段 4：全量验证

- [x] Task 4.1: 编译验证
  - [x] `dotnet build` 所有服务编译通过

- [x] Task 4.2: UT 验证
  - [x] `dotnet test` Student 服务全部 UT 通过（123）
  - [x] `dotnet test` Mistake 服务全部 UT 通过（70）
  - [x] `dotnet test` User Portal 全部 UT 通过（65）
  - [x] `dotnet test` Teacher Portal 全部 UT 通过（115）
  - [x] `dotnet test` Admin Portal 全部 UT 通过（178）

- [x] Task 4.3: 架构约束验证
  - [x] Mistake `GetPresignedUrl` 不调用 Student gRPC（grep 验证无 `_studentClient.GetPresignedUrlAsync`）
  - [x] 缩略图路径使用 `ThumbnailHelper.GetThumbnailPath`（grep 验证无 `uploads/thumbnails/` 硬编码，仅 Student Program.cs 启动清理逻辑中引用）
  - [x] Student 和 Mistake 的 `GetThumbnailPath` 私有方法已删除（grep 验证仅 ThumbnailHelper.cs 中有）
  - [x] 路径前缀校验生效（Mistake 无法操作 `uploads/` 路径）
  - [x] `IOssService.DeleteAsync` 自动清理关联缩略图（UT 验证）

# Task Dependencies

- Task 1.1 ~ 1.4 可并行
- Task 1.5 依赖 Task 1.1 ~ 1.4
- Task 2.1 ~ 2.3 依赖 Task 1.2 + Task 1.3（需要 ThumbnailHelper + DeleteAsync 自动清理）
- Task 2.4 依赖 Task 2.1（新路径规则生效后再清理旧路径）
- Task 2.5 依赖 Task 2.1 ~ 2.4
- Task 3.1 ~ 3.4 依赖 Task 1.2 + Task 1.3 + Task 1.4（需要 ThumbnailHelper + DeleteAsync 自动清理 + 路径前缀校验）
- Task 3.5 依赖 Task 3.1 ~ 3.4
- Task 4.x 依赖所有前置 Task
