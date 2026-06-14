# HumanReview — ruoyu.common

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-02 | OssOptions 硬编码凭据默认值（S3OssService.cs:381-390） | (推荐) 移除默认凭据值，必填项改为 required 或构造时校验非空 | 保留默认值但添加编译警告 #warning | 暂不处理，当前仅开发环境 |
| HR-03 | S3OssService 忽略 IsSecure，始终禁用 SSL（:60-64） | (推荐) 根据 IsSecure 配置决定是否启用 SSL | 强制生产环境启用 SSL，开发环境可禁用 | 暂不处理，当前内网通信 |
| HR-04 | S3OssService.DownloadAsync 将整个文件加载到内存（:119-135） | (推荐) 返回流式 Stream，使用 GetObjectAsync 回调流直接传递 | 添加大文件分块下载方法 | 暂不处理，当前文件较小 |

## P1 — 应尽快修复

| ID | 问题 | 方案 A | 方案 B | 方案 C | 批复 |
|----|------|--------|--------|--------|------|
| HR-05 | 单文件包含 5 个类型（OssBucket、IOssService、OssObjectInfo、S3OssService、OssOptions） | (推荐) 每个类型拆分到独立文件：OssBucket.cs、IOssService.cs、OssObjectInfo.cs、S3OssService.cs、OssOptions.cs | 按职责分组：接口+枚举一个文件，实现一个文件，配置一个文件 | 暂不处理，不影响功能 |
| HR-06 | Bucket 到前缀映射重复 3 次（GenerateObjectPath、ListObjectsWithBucketAsync、BucketToPrefix） | (推荐) 提取静态方法 BucketToPrefix 统一映射，所有调用点引用 | 使用 Dictionary<OssBucket, string> 注册映射 | 暂不处理，当前映射稳定 |
| HR-07 | EnsureBucketExistsAsync 每次上传都调用，增加延迟 | (推荐) 应用启动时检查一次，后续缓存结果 | 使用 Lazy + Volatile.Read 延迟检查一次 | 暂不处理，SeaweedFS 响应快 |
| HR-08 | CopyObjectAsync 硬编码 image/jpeg content-type（:158） | (推荐) 从源对象 StatObject 获取原始 content-type 再复制 | 添加 contentType 参数由调用方传入 | 暂不处理，当前仅复制图片 |
| HR-09 | ObjectExistsAsync 将 0 字节对象视为不存在（:172） | (推荐) 仅检查 StatObject 是否为 null，不判断 Size | 0 字节对象视为特殊情况，单独处理 | 暂不处理，当前无 0 字节对象 |
| HR-10 | 多个 catch 块吞没异常且无日志（DeleteAsync、ObjectExistsAsync 等） | (推荐) 添加 _logger.LogWarning/Error 记录异常，至少保留堆栈 | 使用 throw new InvalidOperationException 包装后重新抛出 | 暂不处理，当前静默失败可接受 |
| HR-11 | DatabaseInitializer 中文日志消息 | (推荐) 统一改为英文日志消息 | 保持中文，在规范中允许日志使用中文 | 暂不处理，不影响功能 |
| HR-12 | 库代码缺少 ConfigureAwait(false)，可能导致死锁 | (推荐) 所有 await 添加 ConfigureAwait(false)，符合库代码规范 | 仅在关键路径添加，非关键路径忽略 | 暂不处理，当前仅 ASP.NET Core 场景 |
