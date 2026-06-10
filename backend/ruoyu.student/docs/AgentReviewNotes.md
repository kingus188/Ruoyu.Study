# Agent Review Notes

## 1. 本轮任务范围

对 `ruoyu.student` 服务文档进行结构性重组：将散落在 `docs/` 根目录的总览类正式文档收拢到 `docs/overview/`，将过程性文档归档到 `docs/temp/`，确保根目录只保留薄入口和审阅记录。

本轮在之前两轮的基础上执行，之前已完成的代码扫描、文档准确性修正、功能点文档整理均保持不变。

## 2. 已完成的文档调整

### 结构性调整（本轮新增）

| 调整 | 说明 |
|------|------|
| 创建 `docs/overview/` 目录 | 收拢原先散落在根目录的 7 份总览文档 |
| 迁移 7 份总览文档到 `overview/` | SystemContext.md、Integration.md、KeyFlows.md、DataOwnership.md、Requirements.md、Design.md、DotNetCodingPolicy.md |
| 创建 `overview/README.md` | 总览文档索引，含阅读建议和跨目录链接 |
| 重写 `docs/README.md` | 从详细索引改为薄根入口，只导航到 overview/ 和各子目录 |
| 修复所有相对链接 | overview/ 内文档的 `./Integration/` → `../Integration/` 等；子目录文档引用总览文档时加 `overview/` 前缀 |
| 创建 `docs/temp/` 目录 | 归档过程性文档 |
| 迁移 DocsOptimizationPlan.md | 从根目录移至 `temp/`，已完成的过程文档不再散落在根目录 |

### 之前已完成的调整（保持不变）

| 类别 | 调整内容 |
|------|----------|
| 顶层文档 | Design.md 移除 Mapster、修正 DispatchRetryWorker 状态、新增数据库双模式章节；KeyFlows.md Mermaid→ASCII；Requirements.md LevelCalculation 标注 [待实现] |
| 数据库文档 | 移除不存在的索引、补充缺失迁移条目 |
| 模块文档 | LevelCalculation 标注 [待实现]；StudentUpdate 补充 Delete 文档；VlAnalyzer 修正 MaxTokens/重复索引；FingerprintCleanup 修正过期字段；ImageRotation/Oss 修正静默捕获描述 |
| 集成文档 | Mistake 补充 Processing 拒绝和 2 个 RPC；Oss 移除不存在的桶保护；VlProvider 修正 Placeholder 场景 |
| 开发执行 | 创建 development/ 目录（LocalSetup、RunAndDebug、Verification） |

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
- **已查阅的代码证据**：`src/Host/Program.cs`；`src/Host/Services/VlImageAnalysis/DispatchRetryWorker.cs`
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
8. **temp/ 目录定期清理**：过程性文档归档后，建议在稳定版本发布时清理
