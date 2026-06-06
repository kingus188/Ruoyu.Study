# 后台服务 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Host | Worker 实现、服务注册 |
| Domain | 队列接口定义 |

## 2. 核心文件

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── UploadAnalysisQueue.cs
└── Host/
    └── Services/
        ├── UploadAnalysisWorker.cs
        ├── FingerprintCleanupWorker.cs
        └── DispatchRetryWorker.cs
```

## 3. Worker 列表

| Worker | 说明 |
|--------|------|
| UploadAnalysisWorker | 上传分析队列处理
| FingerprintCleanupWorker | 指纹定期清理
| DispatchRetryWorker | 分发重试
