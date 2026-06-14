# 验证方法 (Verification)

## 运行测试

```bash
cd src/services/ruoyu.student
dotnet test
```

测试项目：`test/Ruoyu.Study.Student.Domain.Tests.csproj`

### 测试框架

- xUnit + Moq
- 测试基类：`TestBase`

### 共享测试工具

`TestServerCallContextHelper`（原在本项目测试中定义）已迁移到共享测试基础设施项目 `Ruoyu.Study.Testing`。该工具用于构造 gRPC `ServerCallContext` 的测试替身，供 `StudentManagementGrpcServiceTests`、`StudentLearningGrpcServiceTests`、`StudentProfileGrpcServiceTests` 等测试类使用。

> 详见 [ruoyu.common 测试基础设施文档](../../../ruoyu.common/docs/testing-infrastructure.md)。

### 测试覆盖范围

| 测试类 | 覆盖内容 |
|--------|----------|
| StudentProfileDomainServiceTests | 学生档案 CRUD |
| StudentUserMappingDomainServiceTests | 账户关联/解关联/默认学生 |
| StudentOpenSubjectDomainServiceTests | 开放学科设置/查询/清空 |
| ImageUploadDomainServiceTests | 上传/删除/去重/旋转 |
| VlUploadAnalyzerTests | VL 分析器请求/解析/重试 |
| UploadAnalysisWorkerTests | 上传分析 Worker 队列处理 |
| FingerprintCleanupWorkerTests | 指纹清理 Worker 过期判断 |
| ImageFingerprintRepositoryTests | 指纹仓储查询 |
| StudentManagementGrpcServiceTests | 管理 gRPC 服务 |
| StudentLearningGrpcServiceTests | 学习 gRPC 服务 |
| StudentProfileGrpcServiceTests | 学生档案 gRPC 服务 |

## 手动验证清单

### 服务基本可用性

- [ ] 服务启动无错误
- [ ] HTTP 根路径返回运行中消息
- [ ] gRPC 健康检查通过

### 学生档案

- [ ] 创建学生（至少一个 IdentityAccountId）
- [ ] 查询学生列表
- [ ] 更新学生信息
- [ ] 删除学生（级联删除映射和开放学科）

### 账户映射

- [ ] 关联 Identity 账户到学生（幂等）
- [ ] 解除关联（拒绝解除最后一个）
- [ ] 设置默认学生
- [ ] 按账户查询学生列表

### 开放学科

- [ ] 查询可用学科列表（9 个硬编码）
- [ ] 设置学生开放学科
- [ ] 查询学生开放学科（含/不含仅活跃）

### 图片上传

- [ ] 上传图片（创建记录+指纹）
- [ ] 查询上传记录
- [ ] 图片去重检测
- [ ] 旋转图片
- [ ] 删除上传记录

## 覆盖率

当前未配置 coverlet 覆盖率目标。建议核心模块目标 ≥ 80%。
