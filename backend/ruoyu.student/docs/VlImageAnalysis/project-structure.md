# VL 图片分析功能 - 项目结构与文件清单

## 1. 项目结构

VL 图片分析功能涉及以下项目：

```
ruoyu.student/
├── src/
│   ├── Host/                          # 宿主层
│   │   ├── Services/
│   │   │   ├── VlUploadAnalyzer.cs    # VL 分析器实现
│   │   │   ├── UploadAnalysisWorker.cs # 后台处理 Worker
│   │   │   └── IMistakeSubmitter.cs   # 错题提交接口及 gRPC 实现
│   │   └── Program.cs                 # 服务注册
│   │
│   ├── Domain/                        # 领域层
│   │   └── Services/
│   │       ├── IUploadAnalyzer.cs     # 分析器接口 + AnalysisResult/ImageGroup 模型
│   │       ├── VlAnalyzerOptions.cs   # 配置选项
│   │       ├── UploadAnalysisQueue.cs # 内存队列实现
│   │       ├── IUploadAnalysisQueue.cs # 队列接口（同文件）
│   │       └── ImageUploadDomainService.cs # 上传领域服务（入队逻辑）
│   │
│   └── Contract/                      # 契约层
│       └── Protos/
│           └── student.proto          # gRPC 定义
│
├── test/                              # 测试
│   ├── Services/
│   │   └── ImageUploadDomainServiceTests.cs
│   └── Workers/
│       └── UploadAnalysisWorkerTests.cs
│
└── docs/
    └── VlImageAnalysis/              # 功能文档
        ├── requirements.md            # 需求文档
        ├── analyze-interface.md       # 分析接口需求
        ├── vl-api-protocol.md         # VL API 通信协议
        ├── operations.md              # 运维指南（安全/性能/监控/扩展）
        ├── worker-process.md          # Worker 处理流程
        ├── prompt-template.md         # 提示词模板
        ├── mistake-integration.md     # Mistake 服务集成
        └── project-structure.md       # 本文档

ruoyu.common/
└── src/Ruoyu.Study.Common/
    └── Constants/
        ├── SubjectConstants.cs        # 学科常量（编号→名称映射）
        └── GradeConstants.cs          # 年级常量（编号→名称映射）

ruoyu.mistake/
└── src/
    ├── Contract/Protos/
    │   └── mistake.proto              # Mistake gRPC 定义（SubmitMistakeUpload）
    └── Service/
        └── MistakeServiceImpl.cs      # SubmitMistakeUpload 实现
```

## 2. 文件职责清单

| 文件 | 层级 | 职责 |
|------|------|------|
| `VlUploadAnalyzer.cs` | Host | VL API 调用、图片加载、响应解析 |
| `UploadAnalysisWorker.cs` | Host | 后台队列消费、状态管理、分发调度 |
| `IMistakeSubmitter.cs` | Host | 错题提交接口定义 + GrpcMistakeSubmitter 实现 |
| `IUploadAnalyzer.cs` | Domain | 分析器接口 + AnalysisResult/ImageGroup 数据模型 + PlaceholderUploadAnalyzer |
| `VlAnalyzerOptions.cs` | Domain | VL 分析器配置选项类 |
| `UploadAnalysisQueue.cs` | Domain | 基于 Channel 的内存队列实现 |
| `ImageUploadDomainService.cs` | Domain | 上传领域服务（包含入队逻辑） |
| `SubjectConstants.cs` | Common | 学科编号常量和映射 |
| `GradeConstants.cs` | Common | 年级编号常量和映射 |

## 3. 依赖关系

```
VlUploadAnalyzer
  ├── IOssService（下载图片）
  ├── IHttpClientFactory（调用 VL API）
  ├── VlAnalyzerOptions（配置）
  └── SubjectConstants / GradeConstants（提示词生成）

UploadAnalysisWorker
  ├── IUploadAnalysisQueue（消费队列）
  ├── IUploadAnalyzer（调用分析）
  ├── IMistakeSubmitter（分发错题）
  ├── IImageUploadRecordRepository（读取/更新记录）
  ├── IUnitOfWork（持久化）
  └── VlAnalyzerOptions（判断是否配置）

GrpcMistakeSubmitter
  └── MistakeGrpcService.MistakeGrpcServiceClient（gRPC 客户端）
```

## 4. 外部依赖

| 依赖 | 用途 |
|------|------|
| VL 大模型 API | 图片内容识别（学科/年级/分组） |
| OSS 服务 | 图片存储和读取 |
| Mistake gRPC 服务 | 错题记录创建 |
| PostgreSQL | 上传记录持久化（Worker 仅在 PostgreSQL 环境启用） |

## 5. 配置项

在 `appsettings.json` 中的配置节 `VlAnalyzer`：

```json
{
  "VlAnalyzer": {
    "ApiKey": "",
    "ApiBaseUrl": "https://api.siliconflow.cn/v1",
    "Model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
    "MaxTokens": 1024,
    "Temperature": 0.1,
    "MaxImagesPerRequest": 5,
    "RequestTimeoutSeconds": 60,
    "MaxRetries": 2,
    "RetryDelayMs": 1000
  }
}
```

**关键判断**：`ApiKey` 非空时 `IsConfigured=true`，Worker 启用 VL 分析；否则使用 PlaceholderUploadAnalyzer，所有记录直接标记 Completed。