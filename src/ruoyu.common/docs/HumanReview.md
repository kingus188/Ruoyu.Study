# HumanReview — ruoyu.common

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

### HR-02: OssOptions 硬编码凭据默认值

- **问题**：S3OssService.cs:381-390 OssOptions 类中 AccessKey/SecretKey 有硬编码默认值 "seaweedfs_admin"
- **A** (推荐)：移除默认凭据值，必填项改为 required 或构造时校验非空
- **B**：保留默认值但添加编译警告 #warning
- **C**：暂不处理，当前仅开发环境
- **批复**：C — 测试环境凭据由脚本/环境注入，非默认值，当前风险可控

### HR-03: S3OssService 忽略 IsSecure

- **问题**：S3OssService.cs:60-64 构造函数中 `.WithSSL(false)` 硬编码，忽略 OssOptions.IsSecure 配置
- **A** (推荐)：根据 IsSecure 配置决定是否启用 SSL
- **B**：强制生产环境启用 SSL，开发环境可禁用
- **C**：暂不处理，当前内网通信
- **批复**：C — 内网通信，不影响功能正确性

### HR-04: S3OssService.DownloadAsync 将整个文件加载到内存

- **问题**：S3OssService.cs:119-135 DownloadAsync 将整个文件内容加载到 MemoryStream，大文件可能 OOM
- **A** (推荐)：返回流式 Stream，使用 GetObjectAsync 回调流直接传递
- **B**：添加大文件分块下载方法
- **C**：暂不处理，当前文件较小
- **批复**：C — 测试环境文件大小可控，暂不处理

## P1 — 应尽快修复

### HR-05: 单文件包含 5 个类型

- **问题**：S3OssService.cs 包含 OssBucket、IOssService、OssObjectInfo、S3OssService、OssOptions 五个类型
- **A** (推荐)：每个类型拆分到独立文件：OssBucket.cs、IOssService.cs、OssObjectInfo.cs、S3OssService.cs、OssOptions.cs
- **B**：按职责分组：接口+枚举一个文件，实现一个文件，配置一个文件
- **C**：暂不处理，不影响功能
- **批复**：C — 代码卫生类，不影响功能正确性

### HR-06: Bucket 到前缀映射重复 3 次

- **问题**：GenerateObjectPath、ListObjectsWithBucketAsync、BucketToPrefix 三处各自定义了 Bucket→前缀映射
- **A** (推荐)：提取静态方法 BucketToPrefix 统一映射，所有调用点引用
- **B**：使用 Dictionary<OssBucket, string> 注册映射
- **C**：暂不处理，当前映射稳定
- **批复**：C — 映射稳定，暂不重构

### HR-07: EnsureBucketExistsAsync 每次上传都调用

- **问题**：UploadAsync 每次调用都执行 EnsureBucketExistsAsync 检查 bucket 是否存在，增加延迟
- **A** (推荐)：应用启动时检查一次，后续缓存结果
- **B**：使用 Lazy + Volatile.Read 延迟检查一次
- **C**：暂不处理，SeaweedFS 响应快
- **批复**：C — 性能影响可忽略

### HR-08: CopyObjectAsync 硬编码 image/jpeg

- **问题**：S3OssService.cs:158 CopyObjectAsync 硬编码 content-type 为 "image/jpeg"
- **A** (推荐)：从源对象 StatObject 获取原始 content-type 再复制
- **B**：添加 contentType 参数由调用方传入
- **C**：暂不处理，当前仅复制图片
- **批复**：C — 当前仅复制图片场景

### HR-09: ObjectExistsAsync 将 0 字节对象视为不存在

- **问题**：S3OssService.cs:172 ObjectExistsAsync 判断 `stat.Size > 0`，0 字节对象返回 false
- **A** (推荐)：仅检查 StatObject 是否为 null，不判断 Size
- **B**：0 字节对象视为特殊情况，单独处理
- **C**：暂不处理，当前无 0 字节对象
- **批复**：C — 当前业务无 0 字节对象

### HR-10: 多个 catch 块吞没异常且无日志

- **问题**：DeleteAsync、ObjectExistsAsync、CheckConnectivityAsync 等方法的 catch 块吞没异常且无日志记录
- **A** (推荐)：添加 _logger.LogWarning/Error 记录异常，至少保留堆栈
- **B**：使用 throw new InvalidOperationException 包装后重新抛出
- **C**：暂不处理，当前静默失败可接受
- **批复**：C — 暂不影响功能，后续统一处理异常日志

### HR-11: DatabaseInitializer 中文日志消息

- **问题**：DatabaseInitializer.cs 中日志消息使用中文
- **A** (推荐)：统一改为英文日志消息
- **B**：保持中文，在规范中允许日志使用中文
- **C**：暂不处理，不影响功能
- **批复**：C — 代码规范类，不影响功能正确性

### HR-12: 库代码缺少 ConfigureAwait(false)

- **问题**：库代码中 await 调用未添加 ConfigureAwait(false)，在非 ASP.NET Core 场景可能导致死锁
- **A** (推荐)：所有 await 添加 ConfigureAwait(false)，符合库代码规范
- **B**：仅在关键路径添加，非关键路径忽略
- **C**：暂不处理，当前仅 ASP.NET Core 场景
- **批复**：C — 当前仅 ASP.NET Core 场景
