# 图片上传管理 - 处理流程文档

## 1. 上传流程

1. 学生上传图片
2. 检查指纹是否存在
3. 创建上传记录，状态 Pending
4. 入队分析
5. VL 分析 Worker 处理

## 2. 状态流转

Pending -> Processing -> Completed/Failed

## 3. FingerprintCleanupWorker 指纹清理后台服务

### 3.1 概述

FingerprintCleanupWorker 是一个后台服务（BackgroundService），定期清理过期的上传记录和关联的图片指纹。

### 3.2 清理策略

根据不同的记录状态，按不同的保留时间清理：

| 状态 | 保留时间 | 说明 |
|------|----------|------|
| Completed | 30 天 | 已完成记录 |
| Failed | 7 天 | 失败记录 |
| Returned | 30 天 | 已退回记录 |
| Pending (stale) | 7 天 | 长期未处理的待处理记录 |

### 3.3 清理流程

```
while (!stoppingToken.IsCancellationRequested)
{
    等待指定间隔（默认 6 小时）
    
    清理已完成的过期记录（30天前）
    清理失败的过期记录（7天前）
    清理已退回的过期记录（30天前）
    清理过期的待处理记录（7天前）
}
```

### 3.4 清理操作

对于每条过期记录：

1. 删除关联的图片指纹记录
2. 删除上传记录
3. 删除 OSS 上的图片文件
4. 提交数据库事务

### 3.5 配置项

| 配置项 | 默认值 | 说明 |
|--------|--------|------|
| `FingerprintCleanup:IntervalHours` | 6 | 清理任务执行间隔（小时） |
| `FingerprintCleanup:CompletedRetentionDays` | 30 | 已完成记录保留天数 |
| `FingerprintCleanup:FailedRetentionDays` | 7 | 失败记录保留天数 |
| `FingerprintCleanup:ReturnedRetentionDays` | 30 | 已退回记录保留天数 |
| `FingerprintCleanup:StalePendingRetentionDays` | 7 | 过期待处理记录保留天数 |
| `FingerprintCleanup:BatchSize` | 500 | 每批处理记录数 |

### 3.6 服务注册

```csharp
// 仅 PostgreSQL 环境启用
if (isPostgreSql)
{
    builder.Services.Configure<FingerprintCleanupOptions>(
        builder.Configuration.GetSection("FingerprintCleanup"));
    builder.Services.AddHostedService<FingerprintCleanupWorker>();
}
```

### 3.7 异常处理

- 单个记录的清理失败不影响其他记录
- OSS 文件删除失败时记录日志但不阻塞流程
- 数据库操作使用事务保证一致性
