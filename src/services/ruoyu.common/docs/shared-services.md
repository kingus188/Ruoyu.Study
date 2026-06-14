# 共享服务

## S3OssService

路径：`Oss/S3OssService.cs`

S3 兼容的对象存储服务，用于上传/下载/删除文件。底层对接 SeaweedFS。

### 桶（Bucket）枚举

| OssBucket 值 | 路径前缀 | 用途 |
|--------------|----------|------|
| Mistakes | mistakes/ | 错题图片 |
| Uploads | uploads/ | 通用上传 |
| Questions | questions/ | 题目图片 |
| Documents | documents/ | 文档文件 |
| Vocabulary | vocabulary/ | 词汇图片发音 |

> `Documents` 和 `Vocabulary` 为新增枚举值，分别供 DocRetrieval 和 Vocabulary 服务使用。

### 配置示例（各服务 appsettings.json）

```json
{
  "Oss": {
    "Endpoint": "ruoyu-seaweedfs:8333",
    "AccessKey": "seaweedfs_admin",
    "SecretKey": "seaweedfs_admin",
    "BucketName": "ruoyu-study",
    "PublicEndpoint": "https://admin.example.com"
  }
}
```

### OssOptions 配置项

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| Endpoint | string | `localhost:8333` | S3 服务端点（内部地址） |
| AccessKey | string | `seaweedfs_admin` | 访问密钥 |
| SecretKey | string | `seaweedfs_admin` | 密钥 |
| BucketName | string | `ruoyu-study` | 存储桶名称 |
| IsSecure | bool | `false` | 是否启用 SSL |
| PublicEndpoint | string? | `null` | 公共访问端点（用于 presigned URL 替换） |

### PublicEndpoint 与 presigned URL 替换

当 `PublicEndpoint` 非空时，`GetPresignedUrlAsync` 生成的预签名 URL 会进行 scheme+host 替换：

- **原始 URL**：`http://ruoyu-seaweedfs:8333/ruoyu-study/mistakes/xxx/image.jpg?X-Amz-Algorithm=...&X-Amz-Signature=...`
- **替换后 URL**：`https://admin.example.com/oss/mistakes/xxx/image.jpg?X-Amz-Algorithm=...&X-Amz-Signature=...`

替换规则：
1. 将 scheme+host 替换为 `{PublicEndpoint}/oss`
2. 保留原始 path 和 query string（包括 S3 签名参数），确保签名验证通过

用途：前端通过 Nginx 反向代理访问 OSS 对象，无需直连内部 SeaweedFS。Nginx `/oss/` location 代理到 SeaweedFS 并 strip `/oss/` 前缀，同时设置 `proxy_set_header Host ruoyu-seaweedfs:8333` 确保 S3 签名验证通过。

> `PublicEndpoint` 为 `null` 时（默认），不进行 URL 替换，行为与变更前一致。

### S3OssService 构造函数

```csharp
public S3OssService(string endpoint, string accessKey, string secretKey, string bucketName,
    string[]? allowedPrefixes = null, string? publicEndpoint = null)
```

新增 `publicEndpoint` 参数，对应 `OssOptions.PublicEndpoint`。各服务在 DI 注册时传入此参数。

### DeleteAsync 自动清理缩略图

`S3OssService.DeleteAsync` 在删除原图时自动删除所有关联缩略图，确保不存在遗漏缩略图的情况。

- 删除原图（非缩略图路径）时，内部调用 `ThumbnailHelper.GetAllThumbnailPaths` 获取所有缩略图路径，逐一删除后再删除原图
- 删除缩略图本身（路径匹配 `_{size}.jpg` 模式）时，只删除该文件，不触发递归清理
- 各服务无需手动调用 `ThumbnailHelper.DeleteWithThumbnailsAsync`，只需调用 `IOssService.DeleteAsync` 即可

## ThumbnailHelper

路径：`Oss/ThumbnailHelper.cs`

静态工具类，提供缩略图路径推导、生成、缓存检查、删除等共享逻辑，所有服务共用。

### 路径推导规则

缩略图与原图存储在同一目录，文件名格式为 `{stem}_{size}.jpg`：

```
原图路径:   {prefix}/{...dirs}/{stem}.{ext}
缩略图路径: {prefix}/{...dirs}/{stem}_{size}.jpg
```

示例：
- 原图 `uploads/2025/06/14/abc/image.jpg` → 缩略图 `uploads/2025/06/14/abc/image_small.jpg`
- 原图 `mistakes/2025/06/14/def/photo.png` → 缩略图 `mistakes/2025/06/14/def/photo_thumbnail.jpg`
- 原图 `questions/2025/01/01/xyz/q1.png` → 缩略图 `questions/2025/01/01/xyz/q1_medium.jpg`

> 此规则一旦上线不可变更，否则会产生孤儿文件。

### 支持的缩略图尺寸

| 尺寸标识 | 最大宽度 | 说明 |
|----------|---------|------|
| thumbnail | 200px | 缩略图 |
| small | 400px | 小图 |
| medium | 800px | 中图 |

### 主要方法

| 方法 | 说明 |
|------|------|
| `GetThumbnailPath(objectPath, size)` | 推导缩略图路径：同目录 + `_size` 后缀 + `.jpg` |
| `GetAllThumbnailPaths(objectPath)` | 返回原图对应的 thumbnail/small/medium 三个缩略图路径 |
| `IsThumbnailPath(objectPath)` | 判断路径是否为缩略图（匹配 `_{size}.jpg` 模式） |
| `GenerateThumbnailAsync(originalStream, objectPath, size, ossService)` | 下载原图→缩放→上传缩略图→返回路径 |
| `GetOrGenerateThumbnailAsync(objectPath, size, ossService, expirySeconds)` | 检查缓存→生成→返回预签名 URL；生成失败时降级返回原图预签名 URL |
| `DeleteWithThumbnailsAsync(objectPath, ossService)` | 删除原图 + 所有尺寸缩略图 |

### 降级策略

缩略图生成过程中发生异常时，降级返回原图预签名 URL，记录 Warning 日志。

## PathPrefixValidator

路径：`Oss/PathPrefixValidator.cs`

路径前缀校验工具，确保每个服务只能操作自己被授权的路径前缀，防止误操作。

### 校验规则

- `IOssService` 的写操作（Upload、Delete、Copy）执行前校验路径是否在允许前缀内
- 路径不在允许前缀内时抛出 `UnauthorizedAccessException`
- 各服务在 DI 注册 `IOssService` 时配置允许的路径前缀

### 各服务允许前缀

| 服务 | 允许路径前缀 | 说明 |
|------|-------------|------|
| Student | `uploads/`、`mistakes/` | 图片上传、迁移、缩略图 |
| Mistake | `mistakes/` | 错题图片读取、缩略图、删除 |
| QuestionBank | `questions/` | 题目图片 |
| DocRetrieval | `documents/` | 文档文件 |
| Vocabulary | `vocabulary/` | 词汇图片发音 |

### 示例

- Mistake 调用 `IOssService.DeleteAsync("uploads/xxx/image.jpg")` → 抛出 `UnauthorizedAccessException`
- Student 调用 `IOssService.DeleteAsync("uploads/xxx/image.jpg")` → 正常执行

## DatabaseInitializer

路径：`Database/DatabaseInitializer.cs`

数据库自动迁移与初始化工具。各服务在启动时调用以确保数据库结构最新。

主要功能：
- 自动检测并应用待执行的 EF Core 迁移
- 兼容遗留数据库（由 EnsureCreated 创建）迁移到 Migrations 模式
- 支持缺失表自动修复（需提供建表 SQL 回调）
- 同时支持 PostgreSQL 和 SQLite
