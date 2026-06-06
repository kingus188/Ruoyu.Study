# 后台服务 - 数据库设计文档

## 1. 概述

后台服务（Worker Services）模块负责处理异步任务，包括上传分析、指纹清理、分发重试等功能。这些服务主要依赖已有的数据表，无需专门的 Worker 表。

## 2. 依赖的数据表

后台服务主要操作以下已设计的数据表：

| 数据表 | 用途 |
|--------|------|
| image_upload_record | 上传记录管理，Worker 分析状态 |
| image_fingerprint | 图片指纹清理 |
| student_open_subjects | 指纹关联学生信息 |

## 3. 队列设计

### 3.1 UploadAnalysisQueue（上传分析队列）

**实现方式：** Channel-based in-memory queue

**数据结构：**
```
UploadAnalysisQueue
├── Channel<Guid> _queue
├── ConcurrentDictionary<Guid, bool> _processing
└── ConcurrentDictionary<Guid, DateTime> _enqueuedTimes
```

**入队时机：**
1. 学生上传图片创建新记录（status=Pending）
2. 学生追加图片到现有记录（status=重置为Pending）
3. 管理员手动重置记录状态为Pending
4. 服务启动时恢复所有Pending记录

**出队时机：**
1. UploadAnalysisWorker 从队列取出记录
2. 检查记录状态是否为Pending
3. 更新状态为Processing
4. 执行VL分析流程

**设计说明：**
- 使用 .NET Channel 实现异步队列
- in-memory 队列，重启后通过数据库恢复
- processing 字典防止同一记录重复处理

## 4. Worker 服务

### 4.1 UploadAnalysisWorker

**功能：** 处理上传记录的VL图片分析

**数据依赖：**
- 读取：image_upload_record
- 写入：image_upload_record, image_fingerprint
- 调用：Mistake服务（gRPC）

**处理流程：**
1. 从队列获取上传记录ID
2. 加载记录，检查状态
3. 调用VL模型分析图片
4. 按分析结果创建错题记录
5. 更新记录状态为Completed/Failed

### 4.2 FingerprintCleanupWorker

**功能：** 定期清理孤立的指纹记录

**数据依赖：**
- 读取：image_fingerprint, image_upload_record
- 删除：image_fingerprint

**清理策略：**
- 检查指纹关联的上传记录是否存在
- 删除关联记录已删除的指纹
- 执行频率：可配置

### 4.3 DispatchRetryWorker

**功能：** 重试失败的分发任务

**数据依赖：**
- 读取：image_upload_record (status=Failed)
- 更新：image_upload_record

**重试策略：**
- 定期扫描Failed状态的记录
- 重置为Pending，重新入队
- 限制重试次数，避免无限循环

## 5. 配置项

### 5.1 VL分析配置 (VlAnalyzer)

| 配置项 | 类型 | 说明 |
|--------|------|------|
| ApiKey | string | SiliconFlow API密钥 |
| ApiBaseUrl | string | API基础URL |
| Model | string | 模型名称 |
| MaxTokens | int | 最大输出token数 |
| Temperature | double | 温度参数 |
| RequestTimeoutSeconds | int | 请求超时时间（秒） |
| MaxRetries | int | 最大重试次数 |
| RetryDelayMs | int | 重试延迟（毫秒） |

### 5.2 指纹清理配置 (FingerprintCleanup)

| 配置项 | 类型 | 说明 |
|--------|------|------|
| Enabled | bool | 是否启用 |
| IntervalMinutes | int | 执行间隔（分钟） |
| BatchSize | int | 每批处理数量 |

## 6. 状态流转

```
                    ┌─────────────────────┐
                    │   image_upload_     │
                    │   record           │
                    └──────────┬──────────┘
                               │
        ┌─────────────────────┼─────────────────────┐
        ▼                     ▼                     ▼
┌───────────────┐   ┌───────────────┐   ┌───────────────┐
│  1=PENDING   │   │  2=PROCESSING │   │  4=FAILED    │
│  (待处理)     │   │  (处理中)     │   │  (失败)      │
└───────┬───────┘   └───────┬───────┘   └───────┬───────┘
        │                   │                   │
        │ 入队              │ 继续处理           │ 重试
        ▼                   │                   │
┌───────────────┐           │                   │
│  2=PROCESSING │◄──────────┘                   │
│  (处理中)     │                               │
└───────┬───────┘                               │
        │                                       │
   ┌────┴────┐                                 │
   ▼         ▼                                 │
┌───────────────┐   ┌───────────────┐           │
│ 3=COMPLETED  │   │ 4=FAILED     │◄──────────┘
│ (已完成)      │   │ (失败)        │
└───────────────┘   └───────────────┘

┌───────────────┐
│ 5=RETURNED   │
│ (已退回)     │
└───────────────┘
```

## 7. 错误处理

### 7.1 异常捕获

- 所有Worker操作都在try-catch中执行
- 异常记录到日志
- 不影响其他记录的处理

### 7.2 重试机制

- VL API 调用失败：自动重试 MaxRetries 次
- 指数退避策略
- 仍然失败则标记为Failed

### 7.3 幂等性

- 重复入队不影响处理
- 使用乐观锁防止并发问题
- status != Pending 时跳过处理
