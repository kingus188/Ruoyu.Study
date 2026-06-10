# Agent Review Notes

## 1. 本轮任务范围

对 `ruoyu.student` 服务进行全量文档整理，以代码为唯一事实源，修正文档与代码的不一致，补齐缺失文档，确保文档可导航、可验证、可继续维护。

本轮在上一轮基础上，额外执行了文档颗粒度审查，确保：
- 顶层文档保持薄（总览 + 导航 + 摘要）
- 新增信息优先下沉到最小责任单元
- 跨模块执行信息放入 `development/` 目录并按主题拆分
- 不新增"大而全"巨型文档

## 2. 已完成的文档调整

### 顶层文档

| 文档 | 调整内容 |
|------|----------|
| README.md | 移除"历史文档"分组；新增 development/ 和 AgentReviewNotes.md 索引条目 |
| Design.md | 移除 Mapster 引用；修正 DispatchRetryWorker 为"已禁用"；标注 Worker 仅 PostgreSQL；新增数据库双模式章节；修正项目依赖图（移除重复行） |
| KeyFlows.md | Mermaid → ASCII 格式 |
| Requirements.md | LevelCalculation 标注为 [待实现] |
| SystemContext.md | 无需修改 |
| Integration.md | 无需修改 |
| DataOwnership.md | 无需修改 |

### 数据库文档

| 文档 | 调整内容 |
|------|----------|
| database/tables/image_upload_record.md | 移除代码中不存在的 `(status, updated_at)` 索引 |
| database/tables/image_fingerprint.md | 移除代码中不存在的 `oss_path` 索引 |
| database/migrations.md | 补充 AddIsDefaultToStudentUserMapping 和 AddRecordTypeToUploadRecord 迁移条目 |

### 模块文档

| 模块 | 调整内容 |
|------|----------|
| StudentProfile/LevelCalculation | 全部 6 文件标注 [待实现] |
| StudentProfile/StudentCreate | 修正姓名长度校验为数据库约束 |
| StudentProfile/StudentUpdate | 补充 DeleteAsync/DeleteStudent 文档；修正 Grade.Unspecified 校验描述 |
| StudentOpenSubject/AvailableSubjectList | 修正为硬编码返回 |
| StudentOpenSubject/OpenSubjectSet | 修正科目范围校验为硬编码 1-9 |
| StudentOpenSubject/OpenSubjectQuery | 补充 HasActiveSubjectAsync 方法签名 |
| ImageUpload/ImageUploadSubmit | 修正 IUploadDispatcher 为"当前未使用" |
| ImageUpload/UploadRecordRevision | 同上 |
| ImageUpload/FingerprintCleanup | 修正过期判断字段为 CreatedAt |
| ImageUpload/ImageRotation | 修正静默捕获描述 |
| VlImageAnalysis/VlAnalyzer | 移除 MaxTokens；补充 Prompt/CompressedImages；修正重复索引处理 |
| VlImageAnalysis/UploadAnalysisWorker | 修正日志级别和消息模板 |
| VlImageAnalysis/MistakeIntegration | 移除不存在的超时逻辑和 ConfigureAwait |

### 集成文档

| 集成点 | 调整内容 |
|------|----------|
| Mistake/RemoveImagesFromRecord | 补充 Processing 状态拒绝；修正幂等策略 |
| Mistake/README.md | 补充 MarkUploadRecordAsReturned 和 DeleteUploadRecordAfterReview 描述 |
| Homework/DispatchToHomework | 补充 HTTP 回退端口说明 |
| Oss/OssImageStorage | 移除不存在的 Uploads 桶保护 |
| Oss/OssObjectList | 移除不存在的桶类型校验和 IsZombie |
| Oss/OssObjectDelete | 移除 Uploads 桶保护；修正指纹清理描述 |
| VlProvider/VlImageAnalysis | 修正 PlaceholderUploadAnalyzer 使用场景 |

### 新增文档

| 文档 | 用途 |
|------|------|
| development/README.md | 开发执行支持入口 |
| development/LocalSetup.md | 本地环境搭建、数据库/OSS/VL 配置 |
| development/RunAndDebug.md | 启动服务、调试方式、常见问题 |
| development/Verification.md | 验证方法、测试命令、手动验证清单 |

## 3. 待人工审核事项

### 3.1 MarkUploadRecordAsReturned 未校验 studentId 归属

- **问题描述**：`MarkUploadRecordAsReturnedAsync` 通过 `GetByIdAsync(id)` 获取记录，不校验 studentId 归属。其他方法使用 `GetByIdAndStudentIdAsync` 校验。
- **已查阅的代码证据**：`src/Domain/Services/ImageUploadDomainService.cs`
- **为什么仍无法完全确认**：可能是设计意图（mistake 是受信调用方），也可能是遗漏
- **建议人工如何复核**：确认 mistake 调用方是否总是传入正确 studentId；如是设计意图，在文档中明确标注

### 3.2 DeleteUploadRecordAfterReview 不删除 OSS 文件

- **问题描述**：`DeleteUploadRecordAfterReviewAsync` 删除 DB 记录和指纹，但不删 OSS 文件。`DeleteUploadRecordAsync` 会删。
- **已查阅的代码证据**：`src/Domain/Services/ImageUploadDomainService.cs`
- **为什么仍无法完全确认**：可能是设计意图（审核后图片已被 mistake 引用），也可能是遗漏
- **建议人工如何复核**：确认 mistake 是否已复制图片；如是设计意图，在文档中说明原因

### 3.3 DispatchRetryWorker 代码保留但已禁用

- **问题描述**：Program.cs 中被注释掉，实现为空操作。代码仍保留。
- **已查阅的代码证据**：`src/Host/Program.cs` 第 102-103 行；`src/Host/Services/VlImageAnalysis/DispatchRetryWorker.cs`
- **为什么仍无法完全确认**：不确定是计划重新启用还是应删除
- **建议人工如何复核**：决定保留或删除

### 3.4 LevelCalculation 功能待实现

- **问题描述**：Level 枚举存在但无领域服务实现。文档已标注 [待实现]。
- **已查阅的代码证据**：`src/Domain/Models/Level.cs`；`src/Domain/Services/StudentProfileDomainService.cs`
- **为什么仍无法完全确认**：不确定是否仍在产品规划中
- **建议人工如何复核**：确认产品需求；如不需要，移除该模块文档

### 3.5 GetAllUploadRecords 无 studentId 时全表扫描

- **问题描述**：未提供 studentId 时遍历所有学生，内存排序分页。潜在性能问题。
- **已查阅的代码证据**：`src/Service/StudentManagementGrpcServiceImpl.cs`
- **为什么仍无法完全确认**：可能是管理后台低频操作，当前可接受
- **建议人工如何复核**：评估使用频率和数据量

### 3.6 UpdateStudent 不校验 Grade.Unspecified

- **问题描述**：CreateStudent 校验 Grade.Unspecified，UpdateStudent 不校验。
- **已查阅的代码证据**：`src/Service/StudentManagementGrpcServiceImpl.cs`
- **为什么仍无法完全确认**：可能是设计意图（允许清空年级）
- **建议人工如何复核**：确认是否需要统一校验策略

### 3.7 DocsOptimizationPlan.md 保留问题

- **问题描述**：`docs/DocsOptimizationPlan.md` 是上一轮优化任务的计划文档，任务已完成。当前 README 未引用它。
- **已查阅的代码证据**：文件内容为优化计划，非参考文档
- **为什么仍无法完全确认**：不确定是否需要保留作为历史记录
- **建议人工如何复核**：如不再需要，可删除；如需保留历史决策，可移至 archive 或保留但不索引

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 | 说明 |
|------|----------|------|------|
| Level 计算规则 | modules/StudentProfile/LevelCalculation/ | [待实现] | Level 枚举有定义但无服务实现 |
| MarkUploadRecordAsReturned 行为 | Integration/Mistake/README.md | 已记录 | 未校验 studentId 归属 |
| DeleteUploadRecordAfterReview 行为 | Integration/Mistake/README.md | 已记录 | 不删除 OSS 文件 |

## 5. 风险与后续建议

1. **DispatchRetryWorker 清理**：建议决定是否删除代码
2. **MarkUploadRecordAsReturned 归属校验**：建议统一归属校验策略
3. **GetAllUploadRecords 性能**：建议在数据量增长前优化
4. **UpdateStudent Grade 校验**：建议与 CreateStudent 保持一致
5. **OssObjectDelete 桶保护**：如需保护 Uploads 桶，需在代码层面添加校验
6. **日志缺失**：多处 catch 静默捕获不记录日志，建议补充 Warning 级别日志
7. **Mistake 集成文档完整性**：MarkUploadRecordAsReturned 和 DeleteUploadRecordAfterReview 仅有简要描述，建议补充完整 6 件套
8. **DocsOptimizationPlan.md 清理**：建议决定是否保留或删除
