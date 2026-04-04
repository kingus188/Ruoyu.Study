# Ruoyu.Study.Grpc.QuestionBank 代码审计报告

## 待修复问题总览

| # | 问题 | 状态 | 修改文件 |
|---|---|---|---|
| 1 | 跨服务操作（DB + OSS）缺乏事务与回滚机制 | ✅ 已完成 | `QuestionBankServiceImpl.cs` |
| 2 | 缓存版本号自增非线程安全 | ✅ 已完成 | `KnowledgeService.cs` |
| 3 | 未释放的 MemoryStream 资源 | ✅ 已完成 | `QuestionBankServiceImpl.cs` |
| 4 | 知识点 IsReferenced 状态更新存在竞态条件与性能问题 (N+1) | ✅ 已完成 | `QuestionKnowledgeService.cs` |
| 5 | 不合理的缩略图前置上传设计 | ✅ 已完成 | `questionbank.common.proto`、`Mistake.cs`、`MinioOssService.cs`、`MistakeService.cs`、`OssServiceTests.cs` |

---

## 1. 跨服务操作（DB + OSS）缺乏事务与回滚机制

**修复状态**: ✅ 已完成

**修改文件**: `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- **更新策略改为"先上新、再写库、后删旧"**：上传新图片到 OSS → 写入数据库 → 成功后删除旧 OSS 文件。避免先删旧文件再写库导致数据损坏。
- **补偿逻辑（Compensation）**：在 `catch` 块中，若数据库写入失败，则立即调用 `DeletePicturesAsync` / `DeleteImagesAsync` 删除刚刚上传的 OSS 文件，防止孤立文件泄漏。
- 覆盖方法：`AddOrUpdateQuestion`、`AddMistake`、`UpdateMistake`

---

## 2. 缓存版本号自增非线程安全

**修复状态**: ✅ 已完成

**修改文件**: `src/Domain/Services/KnowledgeService.cs`

**修复内容**:
- 将 `_cacheVersion++` 替换为 `Interlocked.Increment(ref _cacheVersion)`
- 引入 `using System.Threading;` 命名空间

---

## 3. 未释放的 MemoryStream 资源

**修复状态**: ✅ 已完成

**修改文件**: `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- 在 `AddOrUpdateQuestion`、`AddMistake`、`UpdateMistake` 中，将所有通过 `Select` 创建的 `MemoryStream` 对象统一收集到 `List<(Stream, string, string)>` 中
- 在 `finally` 块中统一遍历并 `Dispose()`，确保无论成功失败资源都能正确释放

---

## 4. 知识点 IsReferenced 状态更新存在竞态条件与性能问题 (N+1)

**修复状态**: ✅ 已完成

**修改文件**: `src/Domain/Services/QuestionKnowledgeService.cs`

**修复内容**:
- **解决 N+1**：用单条带 `GroupBy` / `Where !Any()` 的查询批量找出所有孤儿知识点，替代循环内逐条 `AnyAsync` 查询
- **解决竞态**：改用 `ExecuteUpdateAsync` 批量原子更新所有孤儿知识点的 `IsReferenced = false`，一条 SQL 语句完成更新，无并发窗口

---

## 5. 不合理的缩略图前置上传设计

**修复状态**: ✅ 已完成

**修改文件**:
- `src/Contract/Protos/questionbank.common.proto` — 移除 `thumbs`、`thumb_paths` 字段
- `src/Database/Entity/Mistake.cs` — 移除 `ThumbPaths` 列和 `ThumbPathList` 属性
- `src/Database/Oss/MinioOssService.cs` — 移除 `OssBucket.Thumbs`、生成路径中的 `thumbs` 分支
- `src/Domain/Services/MistakeService.cs` — 移除 `IOssMistakeService.UploadThumbAsync`、`UploadThumbsAsync` 接口和实现
- `src/Service/Mapping/MappingConfig.cs` — 移除 `ThumbPaths` 映射
- `test/Services/OssServiceTests.cs` — 移除 2 个缩略图相关测试

**修复内容**:
- 彻底删除缩略图相关字段、存储桶和上传接口，不再在数据库和 OSS 中保存独立缩略图
- 原图路径直接返回给客户端，由客户端或 CDN 层按需实时生成缩略图（参数化 URL 方式）

---

## 历史已修复问题存档

- ✅ GetQuestionsByKnowledge 分页获取逻辑有性能隐患已修复（下推至数据库层执行）
- ✅ 批量移除题目关联时未恢复知识点 IsReferenced 状态已修复
- ✅ 删除图片文件时未能同步清理 OSS 存储中的文件已修复
- ✅ Question 和 Mistake 的图片地址获取逻辑缺失已修复
- ✅ Mistake 服务图片/缩略图上传缺失已修复（利用 `_ossMistakeService.UploadImagesAsync` 补充上传逻辑）
- ✅ Knowledge 父级死循环检测已修复（使用 `WouldCreateCycleAsync` 递归检测防呆）
- ✅ FluentValidation 验证器未生效已修复（增加了 `GrpcValidationInterceptor`）
- ✅ MinIO 配置项容错性弱已修复（启动时调用 `CheckConnectivityAsync` 检测并输出日志）
- ✅ Knowledge Name 全局唯一约束错误已修复（修改为学科、年级、名称联合唯一）
- ✅ 分页参数无防御导致异常已修复（为所有分页服务添加最小值防御）
