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

### 配置示例（各服务 appsettings.json）

```json
{
  "Oss": {
    "InternalEndpoint": "10.20.30.40:8333",
    "InternalSecure": false,
    "AccessKey": "seaweedfs_admin",
    "SecretKey": "seaweedfs_admin",
    "BucketName": "ruoyu-study",
    "PublicBaseUrl": "https://ry.zhoufan.asia/oss"
  }
}
```

### OssOptions 配置项

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| InternalEndpoint | string | `localhost:8333` | 后端上传、下载、删除和连通性检查使用的 S3 地址，格式为 `host:port` |
| InternalSecure | bool | `false` | 内部 S3 连接是否使用 HTTPS |
| AccessKey | string | `seaweedfs_admin` | 访问密钥 |
| SecretKey | string | `seaweedfs_admin` | 密钥 |
| BucketName | string | `ruoyu-study` | 存储桶名称 |
| PublicBaseUrl | string? | `null` | 浏览器访问预签名对象的公共基础 URL，可包含路径前缀 |

### 内部访问与公共预签名地址

`S3OssService` 使用两个职责不同的 MinIO 客户端：

- 内部客户端连接 `InternalEndpoint`，执行上传、下载、复制、删除、列表和连通性检查。
- 预签名客户端使用 `PublicBaseUrl` 的 scheme 和 authority 生成签名，因此签名中的 `Host` 是公共域名，不依赖 Docker DNS 或 SeaweedFS 内网地址。

当 `PublicBaseUrl=https://ry.zhoufan.asia/oss` 时，返回地址形如：

```text
https://ry.zhoufan.asia/oss/ruoyu-study/mistakes/.../image.jpg?X-Amz-Algorithm=...&X-Amz-Signature=...
```

公共路径前缀 `/oss` 在签名生成后插入；公网 Nginx 必须 strip 该前缀，并把公共请求的 `Host` 原样转发给 SeaweedFS。仓库内只有 User Web 的 Nginx 提供此只读代理（`GET`/`HEAD`），实际 `proxy_pass` 地址由部署人员在挂载的 `conf/nginx.conf` 中维护。上传、复制和删除继续走后端内部客户端。

`PublicBaseUrl` 为 `null` 时，预签名 URL 使用 `InternalEndpoint`。

### S3OssService 构造函数

```csharp
public S3OssService(OssOptions options, string[]? allowedPrefixes = null)
```

构造函数从统一的 `OssOptions` 创建内部客户端和预签名客户端；调用方只需按需传入允许操作的对象路径前缀。

### DeleteAsync 自动清理缩略图

`S3OssService.DeleteAsync` attempts best-effort thumbnail cleanup before deleting the original. Its boolean result does not report ignored thumbnail failures.

- 删除原图（非缩略图路径）时，内部调用 `ThumbnailHelper.GetAllThumbnailPaths` 获取所有缩略图路径，逐一删除后再删除原图
- 删除缩略图本身（路径匹配 `_{size}.jpg` 模式）时，只删除该文件，不触发递归清理
- Durable assignment cleanup explicitly checks every thumbnail with `DeleteIfExistsAsync` before deleting the original; failures remain retryable.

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

## GuardedImageDecoder

路径：`Oss/GuardedImageDecoder.cs`。缩略图、Student 图片旋转和 Mistake VL 压缩共用这个自动解码入口。

`Load(byte[])` 与 `LoadAsync(Stream, CancellationToken)` 在调用 Magick.NET 原生解码前按实际字节识别 BigTIFF（大小端魔数 43），验证完整主 IFD 链的 header、目录位置、entry count 与实际剩余长度、完整 next 指针及严格前进限制。count 先通过除法比较再计算目录末尾，防止乘法/加法溢出；目录数量沿用解码器的上限。结构不合法抛出固定英文 `InvalidDataException`，不记录图片内容或摘要。

普通 TIFF 和 PNG/JPEG/GIF/BMP/PBM/PGM/PPM/TGA/WebP/QOI 交给固定 Magick.NET-Q8-AnyCPU 15.0.0 解码。`DecodedImage` 只公开尺寸、帧数、等比例缩放、直角旋转与 JPEG 字节，不公开原生对象。读取所有帧并以第一帧输出 JPEG；不自动转正或转换 ICC 色域，保留 PNG 内嵌 ICC 字节；手动直角旋转移除 EXIF orientation 而保留其余元数据，丢弃 alpha 通道而保留 RGB（未赋色的透明像素为黑）。缩略图允许放大小图，采用 Catrom 重采样和既有尺寸取整；VL 只缩小超过 768 的长边，质量 85。默认 JPEG 质量沿用 JPEG 输入质量，其余输入为 75。16 位输入最终转为 8 位 JPEG，固定旧输出样本验证平均 RGB 误差不超过 3。流从当前起点读取；检查保存并恢复位置。非零起点及不可寻址流只缓冲一次，检查和解码使用同一份从零开始的图片字节，缓冲在成功、失败和取消时均释放，调用者继续拥有原流。缩略图对可寻址原流仍从零开始，缓存命中和生成失败返回原图 URL 的行为保持。

调用方须在一次处理期间独占输入，不并发改写流或数组。该检查只缓解 BigTIFF 主目录 count 与物理字节不匹配的解码循环，不是完整图像验证器，不提供通用 CPU/内存上限或硬实时取消，也不证明所有原生组件没有漏洞。Magick.NET 15.0.0 含 ImageMagick 7.1.2-33；[上游发布](https://github.com/dlemstra/Magick.NET/releases/tag/15.0.0)和[安全公告](https://github.com/ImageMagick/ImageMagick/security/advisories)需持续核对。回滚此检查会重新暴露该风险。

安全策略由 Common 内部一次初始化，在首次读取前加载，之后不按请求放宽。module/coder 默认全拒绝，仅开放上述栅格与必要别名；禁止 delegates、网络模块和 `@` 间接路径。只接收字节/流，不把用户输入用作 filename/URI。内存缓存 256 MiB、映射缓存 512 MiB、磁盘缓存 2 GiB，线程 1；Area=128MP 是缓存转磁盘阈值而非硬像素上限，宽高边界沿 Int32 表示范围，帧链上限沿既有 65533。原生处理时间策略为每幅图像 120 秒，不是任意原生循环都能强制中断的保证。缓存用系统临时目录，不写业务存储；总进程内存仍包含输入缓冲、编码结果与其它服务工作，不能等同缓存上限。

所有实际发布产物携带包自带的 `Magick.NET.Notice.txt`（包含 Magick.NET、ImageMagick 和第三方组件许可）；原生 RID 资产由 NuGet 传递到 Host publish，Linux glibc 目标须在对应 .NET 10 容器验收，不依赖全局 ImageMagick。固定 golden JSON 来自迁移前编码器输出，测试无旧运行依赖。代码回退会恢复已移除依赖的风险；既有 BigTIFF 校验必须保留，不重写历史图片、缩略图或来源快照。

恶意输入回归必须以外层进程超时运行，避免检查回归后无限解码挂住测试进程：

```bash
timeout --kill-after=5s 120s dotnet test src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj --configuration Release --filter 'FullyQualifiedName~GuardedImageDecoderTests|FullyQualifiedName~ThumbnailHelperTests'
```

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
| Mistake | `mistakes/`、`uploads/` | 错题图片读取、迁移、缩略图、删除 |
| QuestionBank → Quaestura（已迁出，ADR-0011） | `questions/`（外部仓库主责） | 本仓库不再配置或部署其 OSS 访问 |
| DocLibrary → Doctheca（已迁出，ADR-0012） | `documents/`（外部仓库主责；新原件/产物由 StructaDoc 主责，存量只读兼容） | 本仓库不再配置或部署其 OSS 访问 |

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
- 支持 PostgreSQL

## Idempotent object cleanup

`IOssService.DeleteIfExistsAsync(path)` treats an already missing object as a
successful cleanup while preserving storage errors. Its default implementation
uses S3's idempotent `DeleteAsync`; `LocalFileOssService` implements the same
contract with filesystem deletion, including missing parent directories. The
existing `DeleteAsync`/`DeleteManyAsync` behavior is unchanged for other callers.
Teacher assignment cleanup uses this operation for original files, thumbnails
and retained staging copies; a failed S3 deletion is never converted to success
using `ObjectExistsAsync`, which cannot distinguish absence from a storage error.
