# HumanReview — ruoyu.common

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-01 | LocalFileOssService 路径遍历漏洞 | LocalFileOssService.cs:182-186 | 待修复 | |
| HR-02 | OssOptions 硬编码凭据默认值 | S3OssService.cs:316-320 | 待修复 | |
| HR-03 | S3OssService 忽略 IsSecure，始终禁用 SSL | S3OssService.cs:50-59 | 待修复 | |
| HR-04 | S3OssService.DownloadAsync 将整个文件加载到内存 | S3OssService.cs:111-127 | 待修复 | |

## P1 — 应尽快修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-05 | 单文件包含 5 个类型 | S3OssService.cs | 待修复 | |
| HR-06 | Bucket 到前缀映射重复 3 次 | S3OssService.cs | 待修复 | |
| HR-07 | EnsureBucketExistsAsync 每次上传都调用 | S3OssService.cs | 待修复 | |
| HR-08 | CopyObjectAsync 硬编码 image/jpeg content-type | S3OssService.cs | 待修复 | |
| HR-09 | ObjectExistsAsync 将 0 字节对象视为不存在 | S3OssService.cs | 待修复 | |
| HR-10 | 多个 catch 块吞没异常且无日志 | S3OssService.cs | 待修复 | |
| HR-11 | DatabaseInitializer 中文日志消息 | DatabaseInitializer.cs | 待修复 | |
| HR-12 | 库代码缺少 ConfigureAwait(false) | 多处 | 待修复 | |
