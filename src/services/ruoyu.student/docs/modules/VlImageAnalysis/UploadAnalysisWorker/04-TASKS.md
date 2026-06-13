# UploadAnalysisWorker — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 UploadAnalysisWorker.cs 核心实现：确认 ExecuteAsync 流程（启动恢复→循环消费→处理记录）；确认 RecoverPendingRecordsAsync 逻辑（重置 Processing→Pending，重新入队 Pending）；确认 ProcessRecordAsync 流程（查询→状态检查→标记 Processing→分析→提交错题→标记 UnderReview/Failed）；确认 MarkUnderReviewAsync/MarkFailedAsync 乐观重试逻辑。",
    "files": ["src/Host/Services/VlImageAnalysis/UploadAnalysisWorker.cs"],
    "acceptance": "dotnet build；代码走查流程与 DESIGN 数据流一致。",
    "notes": "重点关注外层 try/catch 和乐观并发冲突处理。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 UploadAnalysisQueue.cs 队列实现：确认 Channel 配置（Unbounded, SingleReader=true, SingleWriter=false）；确认 Enqueue 返回 bool；确认 DequeueAsync 支持取消令牌。",
    "files": ["src/Domain/Services/UploadAnalysisQueue.cs"],
    "acceptance": "dotnet build；接口与实现一致。",
    "notes": "队列是内存实现，进程重启后丢失，由启动恢复机制补偿。"
  },
  {
    "id": "REVIEW-03",
    "depends_on": [],
    "action": "评审 Program.cs 中的 DI 注册：确认 Worker、Queue、MistakeSubmitter、Analyzer 仅在 isPostgreSql 条件下注册；确认注册顺序与构造函数参数一致。",
    "files": ["src/Host/Program.cs"],
    "acceptance": "dotnet build；DI 注册与 Worker 构造函数匹配。",
    "notes": "SQLite 环境不应注册这些服务。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行分析器跳过时标记 UnderReview 测试：Mock 分析器返回 Skipped=true，断言记录状态变为 UnderReview，MistakeSubmitter 未被调用。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenAnalyzerSkips_ShouldMarkUnderReview",
    "notes": "验证 FR-07。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行分析器返回分组时提交错题测试：Mock 分析器返回 2 个分组，断言 MistakeSubmitter 被调用 2 次，参数包含正确的 studentId、subject、grade、imagePaths、sourceUploadId。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenAnalyzerReturnsGroups_ShouldCallMistakeForEachGroup",
    "notes": "验证 FR-08。"
  },
  {
    "id": "TEST-03",
    "depends_on": ["TEST-01"],
    "action": "执行记录状态非 Pending 时跳过测试：将记录状态设为 UnderReview，断言 Worker 跳过该记录，MistakeSubmitter 未被调用。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenRecordStatusIsNotPending_ShouldSkip",
    "notes": "验证 FR-03。"
  },
  {
    "id": "TEST-04",
    "depends_on": ["TEST-01"],
    "action": "执行分析器抛异常时标记 Failed 测试：Mock 分析器抛出 InvalidOperationException，断言记录状态变为 Failed。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenAnalyzerThrows_ShouldMarkFailed",
    "notes": "验证 FR-10。"
  },
  {
    "id": "TEST-05",
    "depends_on": ["TEST-01"],
    "action": "执行图片路径为空时标记 UnderReview 测试：创建无图片的记录，断言记录状态变为 UnderReview。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenImagePathsEmpty_ShouldMarkUnderReview",
    "notes": "验证 FR-06。"
  },
  {
    "id": "TEST-06",
    "depends_on": ["TEST-01"],
    "action": "执行 VL 未配置时标记 UnderReview 测试：使用 VlOptionsNotConfigured，断言记录直接标记为 UnderReview，分析器未被调用。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenVlNotConfigured",
    "notes": "验证 FR-05。"
  },
  {
    "id": "TEST-07",
    "depends_on": ["TEST-01"],
    "action": "执行 Mistake 提交失败不影响标记 UnderReview 测试：Mock MistakeSubmitter 抛出异常，断言记录仍标记为 UnderReview。",
    "files": ["test/Workers/UploadAnalysisWorkerTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UploadAnalysisWorkerTests.ProcessRecord_WhenMistakeSubmitFails",
    "notes": "验证 FR-09。"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03", "TEST-04", "TEST-05", "TEST-06", "TEST-07"],
    "action": "在 Release 配置下编译解决方案并运行所有 UploadAnalysisWorker 相关测试。",
    "files": ["src/services/ruoyu.student/*.sln"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~UploadAnalysisWorker",
    "notes": "必须零警告，无测试失败。"
  }
]
```
