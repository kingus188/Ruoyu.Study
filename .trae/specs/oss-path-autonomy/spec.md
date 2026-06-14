# OSS 路径自治与缩略图路径重构 Spec

## Why

当前 OSS 架构存在两个核心问题：

1. **Mistake 代理到 Student 访问 OSS** — Mistake 的 `GetPresignedUrl` 代理到 Student gRPC，增加了无意义的网络跳转；Mistake 删图片/缩略图时也要跨服务操作，编排复杂。
2. **缩略图路径与原图分离** — 当前缩略图存储在 `uploads/thumbnails/` 下，与原图不在同一路径前缀。审核通过后原图迁移到 `mistakes/`，但缩略图仍在 `uploads/thumbnails/`，导致跨路径边界操作和孤儿文件风险。

## What Changes

- **Mistake 服务直连 OSS** — 去除代理到 Student 的 `GetPresignedUrl`，改为直接持有 `IOssService`，操作 `mistakes/` 路径
- **缩略图与原图同目录** — 缩略图路径从 `uploads/thumbnails/{path}_{size}.jpg` 改为 `{dirname}/{stem}_{size}.jpg`，与原图在同一目录
- **ruoyu.common 新增 `ThumbnailHelper`** — 缩略图路径推导 + 生成 + 删除逻辑集中到共享库，所有服务共用
- **ruoyu.common 新增路径前缀校验** — 每个服务只能操作自己的路径前缀，防止误操作
- **`OssBucket` 枚举扩展** — 新增 `Documents`、`Vocabulary` 等枚举值，支持未来服务
- **删原图时同步删缩略图** — `ThumbnailHelper.DeleteWithThumbnailsAsync` 一次调用删除原图 + 所有尺寸缩略图
- **BREAKING**：缩略图路径规则变更，已有 `uploads/thumbnails/` 下的缓存文件需迁移或清理

## Impact

- Affected specs: oss-refactoring（Task R.1 方案反转：Mistake 不再去除 IOssService，而是直连 OSS）、phase5-thumbnails-spec（缩略图路径规则变更）
- Affected code:
  - `ruoyu.mistake/src/Service/MistakeServiceImpl.cs` — GetPresignedUrl 改为直连 OSS
  - `ruoyu.student/src/Service/StudentLearningServiceImpl.cs` — GetThumbnailPath 改为 ThumbnailHelper
  - `ruoyu.common/src/Ruoyu.Study.Common/Oss/` — 新增 ThumbnailHelper、路径前缀校验、OssBucket 扩展
  - `ruoyu.mistake/src/Host/Program.cs` — 恢复 IOssService 注册
  - `ruoyu.mistake/start.sh` — 恢复 OSS 环境变量
  - 各服务 `Program.cs` — 路径前缀校验配置

## ADDED Requirements

### Requirement: Mistake 服务直连 OSS

Mistake 服务 SHALL 直接持有 `IOssService`，操作 `mistakes/` 路径下的 OSS 对象，不再代理到 Student gRPC。

#### Scenario: Mistake 生成预签名 URL
- **WHEN** BFF 调用 Mistake `GetPresignedUrl` 传入 `mistakes/xxx/image.jpg`
- **THEN** Mistake 直接调用 `IOssService.GetPresignedUrlAsync` 生成 URL，不经过 Student 服务

#### Scenario: Mistake 生成缩略图
- **WHEN** BFF 调用 Mistake `GetPresignedUrl` 传入 size=small
- **THEN** Mistake 直接调用 `IOssService` 下载原图、生成缩略图、上传到 `mistakes/xxx/image_small.jpg`

#### Scenario: Mistake 删除错题图片
- **WHEN** Mistake 删除错题时需要清理 OSS 图片
- **THEN** Mistake 直接调用 `IOssService.DeleteAsync` 删除原图和缩略图，不经过 Student 服务

### Requirement: 缩略图与原图同目录

缩略图 SHALL 存储在原图所在目录，文件名格式为 `{stem}_{size}.jpg`。

路径推导规则（唯一且稳定）：
```
原图路径: {prefix}/{...dirs}/{stem}.{ext}
缩略图路径: {prefix}/{...dirs}/{stem}_{size}.jpg
```

示例：
- 原图 `uploads/2025/06/14/abc/image.jpg` → 缩略图 `uploads/2025/06/14/abc/image_small.jpg`
- 原图 `mistakes/2025/06/14/def/photo.png` → 缩略图 `mistakes/2025/06/14/def/photo_thumbnail.jpg`
- 原图 `questions/2025/01/01/xyz/q1.png` → 缩略图 `questions/2025/01/01/xyz/q1_medium.jpg`

#### Scenario: 推导缩略图路径
- **WHEN** 给定原图路径 `mistakes/2025/06/14/abc/image.jpg` 和 size=`small`
- **THEN** 缩略图路径为 `mistakes/2025/06/14/abc/image_small.jpg`

#### Scenario: 推导规则不可变
- **WHEN** 系统运行
- **THEN** 缩略图路径推导规则只有一条：同目录、原文件名加 `_size` 后缀、扩展名改 `.jpg`。此规则一旦上线不可变更，否则会产生孤儿文件

### Requirement: ruoyu.common 新增 ThumbnailHelper

`ruoyu.common` SHALL 提供 `ThumbnailHelper` 静态类，包含缩略图相关的所有共享逻辑：

1. `GetThumbnailPath(string objectPath, string size)` — 路径推导
2. `GetAllThumbnailPaths(string objectPath)` — 返回原图对应的所有尺寸缩略图路径
3. `GenerateThumbnailAsync(Stream originalStream, string objectPath, string size, IOssService ossService)` — 生成缩略图并上传
4. `GetOrGenerateThumbnailAsync(string objectPath, string size, IOssService ossService, int expirySeconds)` — 检查缓存→生成→返回预签名 URL
5. `DeleteWithThumbnailsAsync(string objectPath, IOssService ossService)` — 删除原图 + 所有缩略图

#### Scenario: 删除原图时同步删除缩略图
- **WHEN** 调用 `ThumbnailHelper.DeleteWithThumbnailsAsync("uploads/2025/06/14/abc/image.jpg", ossService)`
- **THEN** 删除 `uploads/2025/06/14/abc/image.jpg`（原图）+ `uploads/2025/06/14/abc/image_thumbnail.jpg` + `uploads/2025/06/14/abc/image_small.jpg` + `uploads/2025/06/14/abc/image_medium.jpg`

#### Scenario: 缩略图生成失败降级
- **WHEN** 缩略图生成过程中发生异常
- **THEN** 降级返回原图预签名 URL，记录 Warning 日志

### Requirement: IOssService.DeleteAsync 自动清理关联缩略图

`IOssService.DeleteAsync` SHALL 在删除原图时自动删除所有关联缩略图，确保不存在遗漏缩略图的情况。各服务不需要手动调用 `ThumbnailHelper.DeleteWithThumbnailsAsync`，只需调用 `IOssService.DeleteAsync` 即可。

实现方式：`S3OssService.DeleteAsync` 内部调用 `ThumbnailHelper.GetAllThumbnailPaths` 获取所有缩略图路径，逐一删除后删除原图。

#### Scenario: 通过 IOssService 删除原图自动清理缩略图
- **WHEN** 任何服务调用 `IOssService.DeleteAsync("uploads/2025/06/14/abc/image.jpg")`
- **THEN** 自动删除原图 + `image_thumbnail.jpg` + `image_small.jpg` + `image_medium.jpg`，无需调用方额外处理

#### Scenario: 删除缩略图本身不触发递归
- **WHEN** 调用 `IOssService.DeleteAsync("uploads/2025/06/14/abc/image_small.jpg")`（路径匹配 `_{size}.jpg` 模式）
- **THEN** 只删除该缩略图文件本身，不触发递归清理

### Requirement: 路径前缀校验

`ruoyu.common` SHALL 提供路径前缀校验机制，每个服务在 DI 中配置允许操作的路径前缀，`IOssService` 的写操作（Upload、Delete、Copy）执行前校验路径是否在允许前缀内。

#### Scenario: Mistake 尝试操作 uploads 路径
- **WHEN** Mistake 服务调用 `IOssService.DeleteAsync("uploads/xxx/image.jpg")`
- **THEN** 抛出 `UnauthorizedAccessException`，操作被拒绝

#### Scenario: Student 操作 uploads 路径
- **WHEN** Student 服务调用 `IOssService.DeleteAsync("uploads/xxx/image.jpg")`
- **THEN** 操作正常执行

#### Scenario: 跨服务迁移操作
- **WHEN** Student 服务执行 `MigrateToMistake`（从 `uploads/` 复制到 `mistakes/`）
- **THEN** Student 服务的允许前缀包含 `uploads/` 和 `mistakes/`，操作正常执行

### Requirement: OssBucket 枚举扩展

`OssBucket` 枚举 SHALL 扩展以支持所有当前和未来的路径前缀：

```csharp
public enum OssBucket
{
    Uploads,      // uploads/
    Mistakes,     // mistakes/
    Questions,    // questions/
    Documents,    // documents/
    Vocabulary,   // vocabulary/
}
```

#### Scenario: Vocabulary 服务上传图片
- **WHEN** Vocabulary 服务调用 `IOssService.UploadAsync(stream, "word.jpg", "image/jpeg", OssBucket.Vocabulary, "2025/06/14")`
- **THEN** 图片上传到 `vocabulary/2025/06/14/word.jpg`

### Requirement: Student 服务启动时清理旧路径缩略图

Student 服务 SHALL 在启动时自动清理 `uploads/thumbnails/` 下的旧缩略图文件。此逻辑为一次性迁移清理，标注为后续版本可删除。

#### Scenario: 启动时清理旧缩略图
- **WHEN** Student 服务启动
- **THEN** 扫描 `uploads/thumbnails/` 前缀下的所有对象，逐一删除（新路径规则下这些文件不再被引用）
- **AND** 记录清理日志（清理了多少文件、总大小等）

#### Scenario: 无旧缩略图时跳过
- **WHEN** Student 服务启动且 `uploads/thumbnails/` 下无对象
- **THEN** 跳过清理，记录日志"无旧缩略图需要清理"

## MODIFIED Requirements

### Requirement: Mistake 服务 OSS 凭证分布

改造前（oss-refactoring spec）：Mistake 不持有 OSS 凭证，通过 Student gRPC 代理操作 → 改造后：Mistake 持有 OSS 凭证，直连操作 `mistakes/` 路径。

### Requirement: OSS 凭证最终分布

| 服务 | 持有凭证 | 允许路径前缀 | 用途 |
|------|---------|-------------|------|
| Student | 是 | `uploads/`、`mistakes/`（迁移用） | 图片上传、迁移、缩略图 |
| Mistake | 是 | `mistakes/` | 错题图片读取、缩略图、删除 |
| QuestionBank | 是 | `questions/` | 题目图片 |
| DocRetrieval | 是 | `documents/` | 文档文件 |
| Vocabulary（未来） | 是 | `vocabulary/` | 词汇图片发音 |
| User Portal | 否 | — | 通过 gRPC 代理 |
| Teacher Portal | 否 | — | 通过 gRPC 代理 |
| Admin Portal | 是 | 全部（只读 + 有限写） | 审计浏览 |

### Requirement: 缩略图存储路径规则

旧规则：`thumbnails/{原路径去掉前缀}_{size}.jpg`，实际存储在 `uploads/thumbnails/` 下 → 新规则：与原图同目录，`{dirname}/{stem}_{size}.jpg`。

### Requirement: 跨服务操作规则

- Mistake 需要迁移图片时，仍通过 Student gRPC `MigrateToMistake`（因为源路径在 `uploads/`）
- Mistake 读取/删除 `mistakes/` 路径下的图片时，直连 OSS，不再代理到 Student
- BFF 层需要读取图片时，根据路径前缀调用 Student 或 Mistake gRPC `GetPresignedUrl`
- Admin Portal 审计浏览可直接读 OSS，删除/移动操作需配合通用 gRPC 清理关联数据

## REMOVED Requirements

### Requirement: Mistake GetPresignedUrl 代理到 Student
**Reason**: 代理增加了无意义的网络跳转，且导致 Mistake 无法直接删除自己的缩略图
**Migration**: Mistake 直接持有 IOssService，操作 `mistakes/` 路径

### Requirement: 缩略图存储在 thumbnails/ 独立路径
**Reason**: 缩略图与原图分离导致跨路径边界操作和孤儿文件风险
**Migration**: 缩略图与原图同目录，路径推导规则极简化
