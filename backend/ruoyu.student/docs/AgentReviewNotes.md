# Agent Review Notes

## 1. 本轮任务范围

确保所有文档自解释（原则 20）：目录职责、阅读顺序、功能点定位方式、上下级关系必须由 README.md 和各级目录 README 自身说清楚，不依赖外部执行提示词补充说明。

本轮在之前三轮的基础上执行，之前已完成的代码扫描、文档准确性修正、功能点文档整理、目录结构重组均保持不变。

## 2. 已完成的文档调整

### 自解释性增强（本轮新增）

| 调整 | 说明 |
|------|------|
| 重写 `docs/README.md` | 新增"目录职责"表格（负责/不负责）、"信息查找规则"节；服务定位说明 |
| 重写 `overview/README.md` | 新增"本目录职责"/"本目录不负责"节；文档索引增加"何时查阅"列 |
| 重写 `modules/README.md` | 新增组织方式树形图、6 件套各文件职责表（回答什么问题/何时查阅） |
| 重写 `Integration/README.md` | 同上；每个交互点增加一句话说明 |
| 重写 `development/README.md` | 新增"何时来这里 vs 去模块文档"判断指引；主题文件增加"何时查阅"列 |

### 之前已完成的调整（保持不变）

| 类别 | 调整内容 |
|------|----------|
| 顶层文档 | Design.md 移除 Mapster、新增数据库双模式章节；KeyFlows.md Mermaid→ASCII |
| 数据库文档 | 移除不存在的索引、补充缺失迁移条目 |
| 模块文档 | StudentUpdate 补充 Delete 文档；VlAnalyzer 修正 MaxTokens/重复索引；FingerprintCleanup 修正过期字段；ImageRotation/Oss 修正静默捕获描述 |
| 集成文档 | Mistake 补充 Processing 拒绝和 2 个 RPC；Oss 移除不存在的桶保护；VlProvider 修正 Placeholder 场景 |
| 开发执行 | 创建 development/ 目录（LocalSetup、RunAndDebug、Verification） |

## 3. 待人工审核事项

### 3.1 ~~MarkUploadRecordAsReturned 未校验 studentId 归属~~（已修复）

- **问题描述**：`MarkUploadRecordAsReturnedAsync` 通过 `GetByIdAsync(id)` 获取记录，不校验 studentId 归属。其他方法使用 `GetByIdAndStudentIdAsync` 校验。
- **已查阅的代码证据**：`src/Domain/Services/ImageUploadDomainService.cs`
- **修复结果**：已改为 `GetByIdAndStudentIdAsync(id, studentId)`，与其他方法保持一致，校验 studentId 归属关系。

### 3.2 ~~DeleteUploadRecordAfterReview 不删除 OSS 文件~~（已确认为设计意图）

- **问题描述**：`DeleteUploadRecordAfterReviewAsync` 删除 DB 记录和指纹，但不删 OSS 文件。`DeleteUploadRecordAsync` 会删。
- **已查阅的代码证据**：`src/Domain/Services/ImageUploadDomainService.cs`
- **确认结果**：这是设计意图。该方法由 mistake 服务在审核完成后调用，此时 mistake 已复制/处理了图片，student 侧无需再清理 OSS 文件。Proto 消息包含 studentId，代码使用 `GetByIdAndStudentIdAsync` 校验归属。

### 3.4 ~~LevelCalculation 功能~~（已移除）

- **处理结果**：Level 枚举、CalculateLevel 方法、相关测试及模块文档已全部移除。

### 3.5 ~~GetAllUploadRecords 无 studentId 时全表扫描~~（已处理）

- **问题描述**：未提供 studentId 时遍历所有学生，内存排序分页。潜在性能问题。
- **已查阅的代码证据**：`src/Service/StudentManagementGrpcServiceImpl.cs`
- **处理结果**：已在 proto 文件和服务实现中添加注释标记：StudentManagementGrpcService = "管理端服务：仅供 admin_portal 调用"，StudentLearningGrpcService = "学习端服务：面向 user_portal、teacher_portal 和 mistake 服务"。文档已同步更新。

### 3.6 ~~UpdateStudent 不校验 Grade.Unspecified~~（已修复）

- **问题描述**：CreateStudent 校验 Grade.Unspecified，UpdateStudent 不校验。
- **已查阅的代码证据**：`src/Service/StudentManagementGrpcServiceImpl.cs`
- **修复结果**：已添加 `if (request.Grade == 0) throw new RpcException(new Status(StatusCode.InvalidArgument, "Grade is required"))`，与 CreateStudent 保持一致。

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 | 说明 |
|------|----------|------|------|
| Level 计算规则 | ~~已移除~~ | ~~已移除~~ | Level 枚举、CalculateLevel 方法及模块文档已全部移除 |
| MarkUploadRecordAsReturned 行为 | Integration/Mistake/README.md | 已记录 | 已校验 studentId 归属（已修复） |
| DeleteUploadRecordAfterReview 行为 | Integration/Mistake/README.md | 已记录 | 不删除 OSS 文件为设计意图（已确认） |

## 5. 风险与后续建议

1. ~~**MarkUploadRecordAsReturned 归属校验**：建议统一归属校验策略~~（已修复）
2. **GetAllUploadRecords 性能**：建议在数据量增长前优化
3. ~~**UpdateStudent Grade 校验**：建议与 CreateStudent 保持一致~~（已修复）
4. ~~**OssObjectDelete 桶保护**：如需保护 Uploads 桶，需在代码层面添加校验~~（已修复）
5. ~~**日志缺失**：多处 catch 静默捕获不记录日志，建议补充 Warning 级别日志~~（FingerprintCleanupWorker 已修复）
6. **Mistake 集成文档完整性**：MarkUploadRecordAsReturned 和 DeleteUploadRecordAfterReview 仅有简要描述，建议补充完整 6 件套
7. **temp/ 目录定期清理**：过程性文档归档后，建议在稳定版本发布时清理
