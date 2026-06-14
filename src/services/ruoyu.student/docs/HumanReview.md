# HumanReview — ruoyu.student

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-01 | GetAllUploadRecords 无 studentId 时全表扫描+内存分页，可能 OOM | StudentManagementGrpcServiceImpl.cs:399-417 | 待修复 | |
| HR-02 | stream.ReadAsync 不保证完整读取，导致 SHA256 哈希错误、去重失效 | ImageUploadDomainService.cs:213-214,750-752,811-813 | 待修复 | |
| HR-03 | CreateReturnedRecordAsync 下载失败时用 GUID 伪造哈希，污染指纹数据 | ImageUploadDomainService.cs:749-758 | 待修复 | |
| HR-04 | VlUploadAnalyzer 每次重试创建新 HttpClient，违背 IHttpClientFactory 设计 | VlUploadAnalyzer.cs:201-202 | 待修复 | |
| HR-05 | GrpcUploadDispatcher 构造函数注入原始 string，健康检查地址硬编码端口映射 | GrpcUploadDispatcher.cs:23-37, Program.cs:91-100 | 待修复 | |

## P1 — 应尽快修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-06 | StudentProfileDomainService.ListAsync N+1 查询 | StudentProfileDomainService.cs:101-112 | 待修复 | |
| HR-07 | StudentUserMappingDomainService.GetStudentsByUserIdAsync N×M 查询 | StudentUserMappingDomainService.cs:65-83 | 待修复 | |
| HR-08 | UploadImagesAsync 双重计算哈希 | ImageUploadDomainService.cs:86,156 | 待修复 | |
| HR-09 | 多个类型定义在同一文件（UploadStatus、Result 类、IUploadAnalyzer 等） | 多处 | 待修复 | |
| HR-10 | 多处中文注释/异常消息，违反编码规范 | ImageUploadDomainService.cs, StudentLearningServiceImpl.cs, DatabaseInitializer.cs, StudentOpenSubjectEntity.cs | 待修复 | |
| HR-11 | UploadImagesFromStagingAsync 去重失败时删除 staging 文件 | ImageUploadDomainService.cs:223,244 | 待修复 | |
| HR-12 | UploadAnalysisWorker 嵌套 try-catch 结构混乱 | UploadAnalysisWorker.cs:115-286 | 待修复 | |
| HR-13 | GrpcUploadDispatcher 死代码（DispatchToHomeworkAsync/DispatchToMistakeAsync） | GrpcUploadDispatcher.cs:69-154 | 待修复 | |
| HR-14 | appsettings.json 包含 mock 凭据 | appsettings.json:14-18 | 待修复 | |
| HR-15 | S3OssService 直接 new 而非通过 DI | Program.cs:46-48 | 待修复 | |
| HR-16 | FingerprintCleanupWorker 逐条删除效率低 | FingerprintCleanupWorker.cs:120-138 | 待修复 | |
