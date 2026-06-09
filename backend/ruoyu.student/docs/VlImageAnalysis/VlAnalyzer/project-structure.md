# VL 图片分析器 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── src/Host/Services/
│   ├── VlUploadAnalyzer.cs              # VL 分析器实现
│   ├── UploadAnalysisWorker.cs          # 后台处理 Worker
│   └── IMistakeSubmitter.cs             # 错题提交接口及 gRPC 实现
├── src/Domain/Services/
│   ├── IUploadAnalyzer.cs               # 分析器接口 + AnalysisResult/ImageGroup 模型
│   ├── VlAnalyzerOptions.cs             # 配置选项
│   ├── UploadAnalysisQueue.cs           # 内存队列实现
│   └── ImageUploadDomainService.cs      # 上传领域服务（入队逻辑）
└── src/Contract/Protos/student.proto    # AnalyzeUploadRecord gRPC 定义
```

## 2. 依赖关系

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
```

## 3. 领域数据结构

```csharp
public class AnalysisResult
{
    public bool Skipped { get; set; }
    public List<ImageGroup> Groups { get; set; } = new();
    public string? RawResponse { get; set; }
    public string? Prompt { get; set; }
    public List<string> CompressedImages { get; set; } = new();
}

public class ImageGroup
{
    public List<int> ImageIndices { get; set; } = new();
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Description { get; set; }
}
```
