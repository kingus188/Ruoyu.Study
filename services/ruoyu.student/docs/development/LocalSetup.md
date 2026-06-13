# 本地环境搭建 (LocalSetup)

## 前置依赖

| 依赖 | 用途 | 版本要求 |
|------|------|----------|
| .NET SDK | 编译运行 | 8.0 |
| PostgreSQL | 生产数据库 | 12+（可选，可用 SQLite 替代） |
| SeaweedFS | OSS 存储 | 可选，可用本地文件系统替代 |

## 数据库配置

### PostgreSQL 模式（推荐用于完整功能测试）

在 `appsettings.json` 或环境变量中配置连接字符串：

```json
{
  "ConnectionStrings": {
    "StudentDb": "Host=localhost;Port=5432;Database=ruoyu_study_student;Username=phil"
  }
}
```

连接字符串包含 `Host=` 或 `Server=` 时自动使用 PostgreSQL。

### SQLite 模式（开发/测试快捷方式）

连接字符串为空或不包含 `Host=`/`Server=` 时自动使用 SQLite，默认路径：

```
data/sqlite/ruoyu_study_student.db
```

**SQLite 模式限制**：
- 不启动 UploadAnalysisWorker
- 不启动 FingerprintCleanupWorker
- VL 分析器未配置时，上传记录直接标记为 UnderReview

### 数据库初始化

服务启动时自动执行迁移（`DatabaseInitializer.InitializeAsync`），无需手动运行迁移命令。

## OSS 配置

### S3 模式（默认）

```json
{
  "Oss": {
    "Endpoint": "localhost:8333",
    "AccessKey": "mock_access_key",
    "SecretKey": "mock_secret_key",
    "BucketName": "ruoyu-study"
  }
}
```

### 本地文件系统模式

设置环境变量 `USE_LOCAL_OSS=1`，可选设置 `OSS_LOCAL_PATH`（默认 `data/oss`）。

## 下游服务地址

| 服务 | 默认地址 | 配置键 |
|------|----------|--------|
| ruoyu.mistake | `http://localhost:5006` | `MistakeService:Address` |
| ruoyu.homework | `http://localhost:5008` | `HomeworkService:Address` |

## VL 分析器配置

```json
{
  "VlAnalyzer": {
    "ApiKey": "",
    "ApiBaseUrl": "https://api.siliconflow.cn/v1",
    "Model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
    "Temperature": 0.1,
    "RequestTimeoutSeconds": 60,
    "MaxRetries": 2,
    "RetryDelayMs": 1000
  }
}
```

- `ApiKey` 为空时，VL 分析器不启用，使用 PlaceholderUploadAnalyzer（上传记录直接标记 UnderReview）
- 启用 VL 需要有效的 SiliconFlow API Key

## 指纹清理 Worker 配置（仅 PostgreSQL）

```json
{
  "FingerprintCleanup": {
    "IntervalHours": 6,
    "CompletedRetentionDays": 30,
    "FailedRetentionDays": 7,
    "ReturnedRetentionDays": 30,
    "StalePendingRetentionDays": 7,
    "BatchSize": 500
  }
}
```
