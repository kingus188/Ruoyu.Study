# 上传分析 Worker - 需求文档

## 1. 概述

UploadAnalysisWorker 是一个后台服务（BackgroundService），负责消费上传分析队列，调用 VL 分析器，将结果提交到 Mistake 服务。

## 2. 功能需求

### 2.1 队列消费

| 项目 | 说明 |
|------|------|
| **触发** | 上传记录创建/追加时，ImageUploadDomainService 将记录 ID 入队 |
| **消费** | Worker 循环读取队列，每条记录处理一次 |
| **并发** | 支持顺序处理，逐条分析 |

### 2.2 状态管理

| 状态 | 说明 | 转移条件 |
|------|------|---------|
| Pending(1) | 待处理 | 初始状态 |
| Processing(2) | 处理中 | Worker 开始处理时标记 |
| Completed(3) | 已完成 | 分析成功并提交错题 |
| Failed(4) | 失败 | 分析过程中发生异常 |

### 2.3 分析流程

1. 从队列获取上传记录 ID
2. 查询上传记录详情（图片路径、学生ID等）
3. 检查 VL 是否配置（IsConfigured）
4. 如未配置：直接标记为 Completed，跳过分析
5. 如已配置：调用 `IUploadAnalyzer.AnalyzeAsync`
6. 分析成功：标记为 Completed，调用 `IMistakeSubmitter.SubmitMistakeUpload`
7. 分析失败：标记为 Failed，记录错误日志

### 2.4 错题提交

分析成功后，调用 Mistake 服务的 `SubmitMistakeUpload` gRPC 接口：
- 参数：studentId、上传记录ID、分组信息（subject、grade、image_indices）
- 由 Mistake 服务负责创建错题条目

### 2.5 PostgreSQL 环境约束

- Worker 仅在 PostgreSQL 环境中启用
- SQLite 测试环境不启用 Worker
- 通过 `isPostgreSql` 标志在 Program.cs 中控制

## 3. 非功能需求

- 异常处理：单条记录失败不影响其他记录
- 重试：调用 VL API 失败时有内置重试机制
- 日志：完整记录每次分析的过程和结果
