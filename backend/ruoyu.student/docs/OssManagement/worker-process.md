# OSS 对象管理 - 配置文档

## 1. 服务配置

OSS 对象管理模块本身不涉及后台 Worker，所有操作均为同步 gRPC 调用。

## 2. 配置项

### 2.1 OSS 服务配置

| 配置项 | 环境变量 | 默认值 | 说明 |
|--------|----------|--------|------|
| `Oss:Endpoint` | - | - | OSS 服务端点 URL |
| `Oss:AccessKey` | - | - | OSS 访问密钥 ID |
| `Oss:SecretKey` | - | - | OSS 访问密钥 |
| `Oss:BucketName` | - | - | 默认存储桶名称 |

### 2.2 本地开发配置

| 配置项 | 环境变量 | 默认值 | 说明 |
|--------|----------|--------|------|
| 本地存储 | `USE_LOCAL_OSS` | `0` | 设为 "1" 启用本地文件存储 |
| 本地路径 | `OSS_LOCAL_PATH` | `data/oss` | 本地存储根目录 |

### 2.3 示例配置

**appsettings.json：**

```json
{
  "Oss": {
    "Endpoint": "https://oss-cn-hangzhou.aliyuncs.com",
    "AccessKey": "your-access-key",
    "SecretKey": "your-secret-key",
    "BucketName": "ruoyu-study"
  }
}
```

**环境变量配置（本地开发）：**

```bash
export USE_LOCAL_OSS=1
export OSS_LOCAL_PATH=/path/to/local/storage
```

## 3. 存储桶配置

### 3.1 桶类型映射

| 桶类型 | 路径前缀 | 用途 |
|--------|----------|------|
| Mistakes | `mistakes/` | 已确认为错题的图片 |
| Questions | `questions/` | 题目相关图片 |
| Uploads | `uploads/` | 学生原始上传图片 |
| Others | `others/` | 其他未分类图片 |

### 3.2 路径生成规则

```csharp
// 上传时生成路径
var path = $"uploads/{studentId}/{timestamp}_{Guid.NewGuid():N}{extension}";

// 移动时转换路径
var destPrefix = bucket switch
{
    OssBucket.Mistakes => "mistakes",
    OssBucket.Questions => "questions",
    _ => "others"
};
```

## 4. 服务注册

```csharp
// Program.cs
var ossOptions = builder.Configuration.GetSection("Oss").Get<OssOptions>() ?? new OssOptions();
var useLocalOss = Environment.GetEnvironmentVariable("USE_LOCAL_OSS") == "1";

if (useLocalOss)
{
    var localPath = Environment.GetEnvironmentVariable("OSS_LOCAL_PATH") ?? "data/oss";
    builder.Services.AddSingleton<IOssService>(new LocalFileOssService(localPath));
}
else
{
    builder.Services.AddSingleton<IOssService>(new S3OssService(
        ossOptions.Endpoint, ossOptions.AccessKey, ossOptions.SecretKey, ossOptions.BucketName));
}
```

## 5. 健康检查

OSS 服务健康检查由服务网格或 API 网关完成，无需在应用层实现。

## 6. 日志配置

| 场景 | 日志级别 | 说明 |
|------|----------|------|
| 对象列表成功 | Information | 记录查询结果数量 |
| 对象删除成功 | Information | 记录删除的路径 |
| 对象移动成功 | Information | 记录源路径和目标路径 |
| OSS 调用失败 | Error | 记录错误详情和堆栈 |
| 并发冲突 | Warning | 记录冲突信息 |
