# 缩略图支持 Spec

## Why
前端列表页和预览组件需要不同尺寸的图片（thumbnail/small/medium/full），当前 `GetPresignedUrl` gRPC 接口虽在 Student proto 中定义了 `size` 字段但实现完全忽略，Mistake proto 甚至没有 `size` 字段。所有尺寸请求都返回原图，导致列表页加载大量全尺寸图片，严重影响性能。

## What Changes
- Student `GetPresignedUrl` 实现缩略图生成与缓存逻辑
- Mistake `GetPresignedUrl` 新增 `size` 字段并实现缩略图逻辑
- 缩略图存储路径：`thumbnails/{原路径去掉前缀}_{size}.jpg`，与原图同 bucket

## Impact
- Affected specs: oss-refactoring 阶段5
- Affected code:
  - `ruoyu.student/src/Service/StudentLearningServiceImpl.cs` — GetPresignedUrl 实现
  - `ruoyu.mistake/src/Service/MistakeServiceImpl.cs` — GetPresignedUrl 实现
  - `ruoyu.mistake/src/Contract/Protos/mistake.proto` — 新增 size 字段
  - `ruoyu.common/src/Ruoyu.Study.Common/Oss/S3OssService.cs` — 可能需要 UploadAsync 支持 folder 参数

## ADDED Requirements

### Requirement: 缩略图生成与缓存

当 `GetPresignedUrl` 请求中 `size` 不为空且不为 `full` 时，系统 SHALL 生成对应尺寸的缩略图并缓存到 OSS。

#### Scenario: 请求缩略图且缓存已存在
- **WHEN** 调用 `GetPresignedUrl(object_path, size="small")` 且 `thumbnails/{hash}_small.jpg` 已存在于 OSS
- **THEN** 直接返回缓存缩略图的预签名 URL，不重新生成

#### Scenario: 请求缩略图且缓存不存在
- **WHEN** 调用 `GetPresignedUrl(object_path, size="small")` 且 OSS 中无对应缓存
- **THEN** 系统下载原图 → 按尺寸规则缩放 → 上传到 `thumbnails/{hash}_small.jpg` → 返回预签名 URL

#### Scenario: 请求原图
- **WHEN** 调用 `GetPresignedUrl(object_path, size="")` 或 `size="full"`
- **THEN** 直接返回原图预签名 URL，不做任何缩放

#### Scenario: 缩略图生成失败
- **WHEN** 下载原图失败或图片处理失败
- **THEN** 降级返回原图预签名 URL，记录 Warning 日志

### Requirement: 尺寸映射规则

系统 SHALL 支持以下 size 值及其像素映射：

| size 值 | 最大宽/高 | 说明 |
|---------|-----------|------|
| `full` 或空 | 原图 | 不缩放 |
| `medium` | 800px | 长边最大 800px |
| `small` | 400px | 长边最大 400px |
| `thumbnail` | 200px | 长边最大 200px |

缩放模式：`ResizeMode.Max`（保持宽高比，长边不超过指定像素）。

### Requirement: 缩略图存储路径规则

缩略图存储路径格式：`thumbnails/{原路径去掉前缀}_{size}.jpg`

示例：
- 原图 `uploads/2025/06/14/abc/image.jpg` → 缩略图 `thumbnails/2025/06/14/abc/image_small.jpg`
- 原图 `mistakes/2025/06/14/def/image.jpg` → 缩略图 `thumbnails/2025/06/14/def/image_small.jpg`

## MODIFIED Requirements

### Requirement: Mistake GetPresignedUrlRequest 新增 size 字段

Mistake proto `GetPresignedUrlRequest` 新增 `string size = 3` 字段，与 Student proto 保持一致。

### Requirement: Student GetPresignedUrl 实现处理 size 参数

当前 `StudentLearningServiceImpl.GetPresignedUrl` 忽略 `request.Size`，需要实现缩略图生成逻辑。

## REMOVED Requirements

无。
