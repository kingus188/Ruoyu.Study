# MistakeIntegration — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 IMistakeSubmitter.cs 接口与实现：确认接口签名（studentId, subject, grade, imagePaths, comments, sourceUploadId, cancellationToken）；确认 GrpcMistakeSubmitter 构造 SubmitMistakeUploadRequest 的字段映射（StudentId, Subject, Grade, ImagePaths, Comments, SourceUploadId）；确认 comments 为 null 时传空字符串。",
    "files": ["src/Host/Services/VlImageAnalysis/IMistakeSubmitter.cs"],
    "acceptance": "dotnet build；接口与实现签名与 DESIGN 一致。",
    "notes": "注意 imagePaths 类型是 IReadOnlyList<string>，不是 List<string>。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 mistake.proto 中 SubmitMistakeUpload 相关定义：确认 SubmitMistakeUploadRequest（student_id, subject, grade, image_paths, comments, source_upload_id）和 SubmitMistakeUploadResponse（success, error_message, created_item_ids）字段编号与类型。",
    "files": ["../ruoyu.mistake/src/Contract/Protos/mistake.proto"],
    "acceptance": "Proto 定义与代码使用一致。",
    "notes": "Proto 字段编号一旦发布不得修改。"
  },
  {
    "id": "REVIEW-03",
    "depends_on": [],
    "action": "评审 Program.cs 中的 DI 注册：确认 GrpcMistakeSubmitter 和 MistakeGrpcServiceClient 的注册方式与地址配置。",
    "files": ["src/Host/Program.cs"],
    "acceptance": "dotnet build；DI 注册与构造函数参数匹配。",
    "notes": "gRPC 客户端地址应通过配置管理。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行 Worker 层错题提交测试：Mock IMistakeSubmitter 返回成功响应，断言 Worker 逐组调用且参数正确（studentId, subject, grade, imagePaths, sourceUploadId）。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenAnalyzerReturnsGroups_ShouldCallMistakeForEachGroup",
    "notes": "验证 FR-01, FR-02。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行 Mistake 提交失败测试：Mock IMistakeSubmitter 抛出 RpcException，断言 Worker 记录 Error 日志但继续处理下一个分组。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenMistakeSubmitFails",
    "notes": "验证 FR-07。"
  },
  {
    "id": "TEST-03",
    "depends_on": ["TEST-01"],
    "action": "执行 comments 为 null 测试：创建分组时 Description 为 null，断言传给 MistakeSubmitter 的 comments 使用 record.Comments 或空字符串。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenCommentsNull",
    "notes": "验证 FR-08。"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03"],
    "action": "在 Release 配置下编译解决方案并运行所有 MistakeIntegration 相关测试。",
    "files": ["src/services/ruoyu.student/*.sln"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~UploadAnalysisWorker",
    "notes": "必须零警告，无测试失败。"
  }
]
```
