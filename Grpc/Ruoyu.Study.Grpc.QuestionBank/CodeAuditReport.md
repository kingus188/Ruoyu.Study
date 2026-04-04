# Ruoyu.Study.Grpc.QuestionBank 代码审计报告

## 待修复问题总览

| # | 问题 | 状态 | 修改文件 |
|---|---|---|---|
| 1 | Mistake 服务图片/缩略图上传缺失 | ✅ 已完成 | `QuestionBankServiceImpl.cs` |
| 2 | Knowledge 父级死循环检测缺失 | ✅ 已完成 | `KnowledgeService.cs` |
| 3 | FluentValidation 验证器未生效 | ✅ 已完成 | `GrpcValidationInterceptor.cs`、`Program.cs` |
| 4 | MinIO 配置项容错性弱 | ✅ 已完成 | `MinioOssService.cs`、`Program.cs` |

---

## 1. Mistake 图片上传缺失

**修复状态**: ✅ 已完成

**修改文件**: `src/Service/QuestionBankServiceImpl.cs`

**修复内容**:
- `AddMistake`: 新增调用 `_ossMistakeService.UploadImagesAsync(imagesWithMeta)` 将客户端传来的 `repeated bytes images` 上传到 MinIO，得到的路径列表通过 setter 赋给 `mistake.ImagePathList = paths`
- `UpdateMistake`: 同样新增图片上传逻辑，支持替换现有图片
- proto 文件 `UpdateMistakeRequest` 新增 `images` 字段

---

## 2. Knowledge 父级死循环检测缺失

**修复状态**: ✅ 已完成

**修改文件**: `src/Domain/Services/KnowledgeService.cs`

**修复内容**:
- `UpdateAsync` 方法返回值扩展为三元组 `(bool success, bool isReferenced, bool wouldCreateCycle)`
- 新增私有方法 `WouldCreateCycleAsync(childId, parentId)`：从目标父节点向上递归遍历祖先链，用 HashSet 记录已访问节点防止异常数据，通过比对节点 ID 判断是否形成循环
- 在设置 `ParentId` 前先调用 `WouldCreateCycleAsync`，若返回 true 则拒绝更新并告知循环引用

---

## 3. FluentValidation 验证器未生效

**修复状态**: ✅ 已完成

**修改文件**:
- `src/Service/Validation/GrpcValidationInterceptor.cs` (新增)
- `src/Host/Program.cs`

**修复内容**:
- 新建 `GrpcValidationInterceptor : Interceptor`，在 `UnaryServerHandler` 中通过反射查找对应 `IValidator<TRequest>` 验证器
- 验证失败时抛出 `RpcException(StatusCode.InvalidArgument, errors)` 拦截请求
- `Program.cs` 中 `AddGrpc` 选项注册拦截器：`options.Interceptors.Add<GrpcValidationInterceptor>()`
- 通过 `AddValidatorsFromAssemblyContaining<QuestionValidator>` 注册所有验证器

---

## 4. MinIO 配置项容错性弱

**修复状态**: ✅ 已完成

**修改文件**:
- `src/Database/Oss/MinioOssService.cs`
- `src/Host/Program.cs`

**修复内容**:
- `IOssService` 接口新增 `Task<bool> CheckConnectivityAsync()` 方法
- `MinioOssService` 实现该方法：调用 `BucketExistsAsync`，若抛出异常则返回 `false`
- `Program.cs` 启动序列中，在数据库创建之后执行连通性检测：
  - 连接成功：输出 `LogInformation("MinIO 连接正常")`
  - 连接失败：输出 `LogWarning("MinIO 连接失败，请检查 OSS 配置和 MinIO 服务状态")`
