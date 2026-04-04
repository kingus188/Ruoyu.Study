# Ruoyu.Study.Grpc.QuestionBank 代码审计报告

通过对 `Ruoyu.Study.Grpc.QuestionBank` 项目代码和文档的详细阅读和分析，代码库在结构和设计模式上整体表现良好。此前发现的核心业务逻辑、数据库约束、配置以及运行时隐患均已修复完成。

经过进一步深度审核，又发现了一些隐蔽的边缘问题和架构优化点，现汇总如下。

## 待修复问题总览

| # | 问题 | 状态 | 修改文件 |
|---|---|---|---|
| 1 | 批量移除题目关联时未恢复知识点 IsReferenced 状态 | ✅ 已完成 | `QuestionKnowledgeService.cs` |
| 2 | 删除图片文件时未能同步清理 OSS 存储中的文件 | ✅ 已完成 | `QuestionBankServiceImpl.cs` |
| 3 | Question 和 Mistake 的图片地址获取逻辑缺失 | ✅ 已完成 | `QuestionBankServiceImpl.cs` |
| 4 | GetQuestionsByKnowledge 分页获取逻辑有性能隐患 | ✅ 已完成 | `QuestionKnowledgeService.cs`、`QuestionBankServiceImpl.cs` |

---

## 1. 批量移除题目关联时未恢复知识点 IsReferenced 状态

**修复状态**: ✅ 已完成

**修改文件**: `src/Domain/Services/QuestionKnowledgeService.cs`

**修复内容**:
- `RemoveAllTagsAsync` 方法在删除 `QuestionKnowledge` 记录后，新增对受影响知识点 ID 的去重收集
- 对每个受影响的 `KnowledgeId`，通过 `AnyAsync` 判断是否仍有其他题目关联
- 若无任何关联，则将该知识点的 `IsReferenced` 设为 `false`，使其可被正常删除

---

## 2. 删除题目/错题时未能同步清理 OSS 存储中的图片

**修复状态**: ✅ 已完成

**修改文件**: `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- `DeleteQuestion`：删除数据库记录前，先通过 `_questionService.GetAsync` 获取题目实体，提取 `PicturePathList` 并调用 `_ossQuestionService.DeletePicturesAsync` 清理 OSS 文件
- `DeleteMistake`：删除前同样获取错题实体，清理 `ImagePathList` 和 `ThumbPathList`
- `UpdateMistake`：替换图片时，先调用 `_ossMistakeService.DeleteImagesAsync` 删除旧图片，再上传新图片

---

## 3. 图片地址获取逻辑缺失（未转换为可访问 URL）

**修复状态**: ✅ 已完成

**修改文件**: `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- 在 `QuestionBankServiceImpl` 中新增私有辅助方法 `ConvertQuestionPicturePathsToUrls` 和 `ConvertMistakeImagePathsToUrls`，通过 `IOssQuestionService.GetPictureUrls()` / `IOssMistakeService.GetImageUrls()` 将相对路径转换为带签名的 Presigned URL
- Mapster 映射阶段保持相对路径不变，在服务层返回 DTO 前统一做 URL 转换
- 覆盖所有返回 QuestionDto/MistakeDto 的端点：`GetQuestion`、`SearchQuestions`、`GetQuestions`、`GetQuestionsByKnowledge`、`AddMistake`、`GetMistake`、`GetMistakeList`

---

## 4. GetQuestionsByKnowledge 分页获取逻辑有性能隐患

**修复状态**: ✅ 已完成

**修改文件**:
- `src/Domain/Services/QuestionKnowledgeService.cs`
- `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- `IQuestionKnowledgeService` 接口新增重载方法 `GetQuestionsByTagAsync(knowledgeId, page, size)` 返回 `(List<string> questionIds, int totalCount)`
- 实现中在数据库层面执行 `Count`、`OrderBy`、`Skip`、`Take`，避免将全量 ID 加载到内存
- `GetQuestionsByKnowledge` 服务端方法改为调用新的分页重载，在数据库层完成分页后仅取当前页 ID，再调用 `_questionService.GetByIdsAsync` 批量获取题目

---

## 历史已修复问题存档

- ✅ Mistake 服务图片/缩略图上传缺失已修复（利用 `_ossMistakeService.UploadImagesAsync` 补充上传逻辑）
- ✅ Knowledge 父级死循环检测已修复（使用 `WouldCreateCycleAsync` 递归检测防呆）
- ✅ FluentValidation 验证器未生效已修复（增加了 `GrpcValidationInterceptor`）
- ✅ MinIO 配置项容错性弱已修复（启动时调用 `CheckConnectivityAsync` 检测并输出日志）
- ✅ Knowledge Name 全局唯一约束错误已修复（修改为学科、年级、名称联合唯一）
- ✅ 分页参数无防御导致异常已修复（为所有分页服务添加最小值防御）
