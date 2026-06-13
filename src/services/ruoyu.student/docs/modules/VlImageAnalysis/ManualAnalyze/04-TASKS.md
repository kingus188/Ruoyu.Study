# ManualAnalyze — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 StudentManagementGrpcServiceImpl.cs 中 AnalyzeUploadRecord 方法：确认参数校验（record_id 格式）、记录查询、无图片处理、分析器调用、响应构造、异常处理逻辑与 DESIGN 数据流一致；确认不修改记录状态、不调用 Mistake 服务。",
    "files": ["src/Service/StudentManagementGrpcServiceImpl.cs"],
    "acceptance": "dotnet build；代码走查流程与 DESIGN 一致。",
    "notes": "重点关注与 Worker 的区别：不修改状态、不提交错题。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 student.proto 中 AnalyzeUploadRecord 相关消息定义：确认 AnalyzeUploadRecordRequest（record_id）、AnalyzeUploadRecordResponse（success, error_message, raw_response, groups, skipped）、AnalyzeImageGroup（image_indices, subject, grade, description）字段与代码一致。",
    "files": ["src/Contract/Protos/student.proto"],
    "acceptance": "dotnet build；Proto 定义与代码使用一致。",
    "notes": "注意 proto 中没有 prompt 和 compressed_images 字段（与旧文档描述不同，以实际 proto 为准）。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02"],
    "action": "执行无效 record_id 测试：传入非 GUID 字符串，断言抛出 RpcException(StatusCode.InvalidArgument)。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_InvalidRecordId",
    "notes": "验证 FR-02。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行记录不存在测试：传入不存在的 GUID，断言抛出 RpcException(StatusCode.NotFound)。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_RecordNotFound",
    "notes": "验证 FR-03。"
  },
  {
    "id": "TEST-03",
    "depends_on": ["TEST-01"],
    "action": "执行无图片记录测试：创建无图片的记录，断言返回 Success=true, Skipped=true。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_NoImages",
    "notes": "验证 FR-04。"
  },
  {
    "id": "TEST-04",
    "depends_on": ["TEST-01"],
    "action": "执行分析成功测试：Mock 分析器返回分组结果，断言 Success=true，Groups 非空，RawResponse 非空，记录状态未被修改。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_Success",
    "notes": "验证 FR-05, FR-06, FR-08。"
  },
  {
    "id": "TEST-05",
    "depends_on": ["TEST-01"],
    "action": "执行分析失败测试：Mock 分析器抛出异常，断言 Success=false，ErrorMessage 非空。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_AnalyzerFails",
    "notes": "验证 FR-07。"
  },
  {
    "id": "TEST-06",
    "depends_on": ["TEST-01"],
    "action": "执行不提交错题测试：确认 AnalyzeUploadRecord 方法中未调用 IMistakeSubmitter。",
    "files": ["test/Service/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~AnalyzeUploadRecord_DoesNotSubmitMistake",
    "notes": "验证 FR-09。"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03", "TEST-04", "TEST-05", "TEST-06"],
    "action": "在 Release 配置下编译解决方案并运行所有 ManualAnalyze 相关测试。",
    "files": ["src/services/ruoyu.student/*.sln"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~AnalyzeUploadRecord",
    "notes": "必须零警告，无测试失败。"
  }
]
```
