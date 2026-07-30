# 测试策略

## 1. 测试层级说明

> **Mock 化重构后的三层策略**：通过引入 MockIdentity（固定 RSA 密钥 JWT）和保留 MockS3Server，删除 MockDbServer，三层测试的依赖隔离更加清晰。

### 1.1 单元测试 (Unit Tests)
- **目标**: 验证独立组件、类、方法的功能正确性
- **范围**:
  - Domain 层业务逻辑
  - 服务类方法
  - 验证器、工具类
- **特点**: 快速执行、不依赖外部资源、易于自动化
- **覆盖目标**: 核心业务逻辑 80%+ 覆盖率
- **Mock 依赖**:
  - 使用 Moq 隔离 gRPC 客户端等外部依赖
  - 使用 EF Core InMemory 替代真实数据库
  - 使用 `TestJwtHelper` 签发测试 JWT，无需启动 Identity 服务

### 1.2 集成测试 (Integration Tests)
- **目标**: 验证多个组件协同工作的正确性
- **范围**:
  - gRPC 服务接口
  - 数据库访问层
  - 服务间通信
  - 外部依赖集成 (如 OSS 服务)
- **特点**: 测试真实环境交互、使用测试数据库
- **工具**: TestContainers、TestInfrastructure 项目
- **Mock 依赖**:
  - 使用 `CustomWebApplicationFactory` 构建测试服务器
  - 使用 `TestAuthHandler` + `TestJwtHelper` 替代真实 Identity 服务
  - 使用 `LocalFileOssService` 替代真实 S3 存储
  - 使用 EF Core InMemory 替代 MockDbServer

### 1.3 端到端测试 (E2E Tests)
- **目标**: 验证完整业务流程从用户角度的正确性
- **范围**:
  - 完整用户操作流程 (如上传图片→转错题)
  - 多服务协同工作
  - API 调用链
- **特点**: 覆盖最关键业务流程、真实环境测试
- **位置**: `tests/integration/` 目录下的 E2E 测试脚本和文档
- **Mock 依赖**:
  - 使用 **MockIdentity**（`TestJwtHelper` 签发固定 RSA 密钥 JWT）替代真实 Identity 服务
  - 保留 **MockS3Server**（端口 8333）模拟 S3 对象存储
  - **删除 MockDbServer**，E2E 测试改用 PostgreSQL 测试数据库（每个服务独立的测试数据库，通过 `ASPNETCORE_ENVIRONMENT=Testing` 激活 `appsettings.Testing.json`）
  - `mockdb_*` 函数已被移除，数据清理通过 psql 命令行工具操作独立测试数据库

## 2. 各服务测试覆盖策略

### 2.1 Identity 服务
- **单元测试**: `QuantumZhou.Identity.Tests/`
  - Domain 服务 (密码哈希、令牌服务、验证器)
  - Repository 模式测试
- **集成测试**:
  - 数据库迁移测试
  - gRPC 接口测试
  - OAuth 流程测试
- **测试覆盖**: 认证授权核心逻辑 100% 覆盖

### 2.2 Student 服务
- **单元测试**: `Ruoyu.Study.Student.Domain.Tests/`
  - 学生管理领域服务
  - 图片上传处理逻辑
  - 签到功能
- **集成测试**:
  - 数据库操作测试
  - gRPC 服务接口测试
  - OSS 服务集成测试 (使用 LocalFileOssService)

### 2.3 Mistake 服务
- **单元测试**: `Ruoyu.Study.Mistake.Domain.Tests/`
  - 错题管理领域服务
  - 复习功能逻辑
- **集成测试**:
  - 与 Student 服务通信测试
  - 图片迁移流程测试

### 2.4 QuestionBank 服务
- **单元测试**: `QuestionBank.Test/`
  - 题目管理服务
  - 知识点关联逻辑
- **集成测试**:
  - 数据库查询性能测试

### 2.5 Common 库
- **单元测试**: `Ruoyu.Study.Common.Tests/`
  - 常量定义验证
  - OSS 服务接口规范
  - 通用工具类

### 2.6 DocLibrary 服务
- **单元测试**: `Ruoyu.Study.DocLibrary.Tests/`
  - 文档上传、解析、索引、检索领域逻辑
  - OpenSearchIndexService 索引管理
- **管理员认证与 JWKS 管线 UT**：
  - 验证 DocLibrary 标准 JwtBearer + OIDC/JWKS 配置、显式登录 Token 验证和 HttpOnly Cookie 提取
  - 无 token 访问受保护端点 → 401
  - 有效 admin JWT → 允许；有效普通用户 JWT → 403
  - 无效 token / 错误密钥签名 / 过期 token / 错误 Issuer/Audience → 401
  - 管理员登录、错误密码、刷新轮换、登出和 Token不出现在响应中
- **QuestionBank internal API UT**：
  - 三个只读 GET 的正确/错误/缺失服务密钥
  - 旧 admin internal 路径和 import-status 写接口不再映射
- **E2E 参考**: [07-doclibrary-jwks-auth.md](./e2e/07-doclibrary-jwks-auth.md)（仅文档，作为 UT 设计参考）

## 3. 测试工具与框架

### 3.1 核心测试框架
- **xUnit**: .NET 单元测试框架
- **Moq**: 模拟框架，用于隔离依赖
- **FluentAssertions**: 更可读的断言语法
- **TestContainers**: 集成测试容器化环境

### 3.2 测试基础设施
- **Ruoyu.Study.Testing**: 共享测试基础设施项目（集中管理跨项目重复的测试工具）
  - `GrpcMockHelper`: gRPC 客户端 Mock 辅助方法（迁移自 user_portal）
  - `TestServerCallContextHelper`: 构造 gRPC `ServerCallContext` 的测试替身（迁移自 student）
  - `TestJwtHelper`: 用固定 RSA 密钥签发测试用 JWT（替代对真实 Identity 服务的依赖）
  - `TestAuthHandler`: ASP.NET Core 测试认证 Handler（迁移自 user_portal）
  - `CustomWebApplicationFactory`: 集成测试 WebApplicationFactory 基类（迁移自 user_portal）
- **Ruoyu.Study.TestInfrastructure**: 测试基础设施项目
  - `LocalFileOssService`: 本地文件系统 OSS 模拟
- **Ruoyu.Study.MockS3Server**: Mock S3 服务
  - 模拟 S3 API 接口
  - 支持基本的对象存储操作
  - 端口: 8333

> **测试体系 Mock 化重构说明**：
>
> 1. `Ruoyu.Study.Testing` 项目将各服务中重复的测试工具类集中到共享项目中，避免重复维护。Mock Identity 服务使用固定 RSA 密钥签发 JWT，集成测试不再依赖真实 Identity 服务。
> 2. 原有 `MockDbServer`（`Ruoyu.Study.MockDbServer`）已被删除，单元/集成测试由 EF Core InMemory 替代；E2E 测试改用 PostgreSQL 测试数据库（每个服务独立的测试数据库，通过 `ASPNETCORE_ENVIRONMENT=Testing` 激活 `appsettings.Testing.json`）。E2E 测试中的 `mockdb_*` 函数已被移除，数据清理通过 psql 命令行工具操作独立测试数据库。
> 3. E2E 测试将使用 **MockIdentity**（`TestJwtHelper`）和 **MockS3Server** 两个 Mock 服务，不再需要真实 Identity 服务和 MockDbServer。
> 4. `testcode/` 目录已重命名为 `tests/integration/`，反映其作为集成测试基础设施的定位。
>
> 详见 [ruoyu.common 测试基础设施文档](../../src/ruoyu.common/docs/testing-infrastructure.md)。

### 3.3 E2E 测试工具
- **grpcurl**: gRPC 服务调用工具
- **curl**: HTTP API 测试
- **Python 脚本**: 自动化测试流程
- **Shell 脚本**: 环境初始化和服务启动
  - `start-integration-env.sh`: 一键启动 MockS3 + MockIdentity，带健康检查等待
  - `run-integration-tests.sh`: 启动环境 → 运行 E2E → 收集结果 → 清理
  - `stop-integration-env.sh`: 停止所有 Mock 测试服务

## 4. CI/CD 测试流程

### 4.1 代码提交阶段
1. **静态代码检查**:
   - IDE 内置分析
   - 编码规范检查

2. **本地单元测试**:
   - 运行所有单元测试
   - 确保无失败测试

### 4.2 Pull Request 阶段
1. **自动化测试**:
   - 运行全部单元测试
   - 运行集成测试
   - 代码覆盖率检查

2. **人工审查**:
   - 测试代码审查
   - 业务逻辑验证

### 4.3 发布前阶段
1. **E2E 测试**:
   - 执行关键业务流程 E2E 测试
   - 验证完整系统功能

2. **性能测试** (可选):
   - 关键接口性能基准测试

## 5. 测试数据策略

### 5.1 测试数据类型
- **单元测试**: 使用内存数据或 Mock 对象
- **集成测试**: 使用测试数据库，每次测试前清理
- **E2E 测试**: 使用完整测试环境，包含测试账户和数据

### 5.2 测试账户
| 角色 | 手机号 | SMS 验证码 | 说明 |
|------|--------|------------|------|
| 学生 | 13800001111 | 123456 | 测试学生账号 |
| 教师 | 13800002222 | 123456 | 测试教师账号 |
| 管理员 | admin/admin123 | N/A | 系统管理员（MockIdentity） |

### 5.3 测试图片资源
- 位置: `tests/integration/` 目录
- 文件: `test_image.png`, `test_image_1.png` 等
- 用途: 图片上传、错题转换等测试

### 5.4 数据清理策略
- **单元测试**: 每个测试独立，不共享状态
- **集成测试**: 使用 TestBase 类管理数据库清理
- **E2E 测试**: 执行前清理数据库和 OSS 数据 (参见 `reset-data.ps1`)

## 6. 测试执行指南

### 6.1 运行单元测试
```bash
# 运行所有单元测试
dotnet test

# 运行特定项目测试
cd src/services/QuantumZhou.Identity/test
dotnet test

# 带覆盖率报告
dotnet test --collect:"XPlat Code Coverage"
```

### 6.2 运行集成测试
```bash
# 确保测试基础设施可用
cd tests/integration/src/Ruoyu.Study.MockS3Server
dotnet run  # 在独立终端运行

# 运行集成测试
dotnet test --filter "FullyQualifiedName~Integration"
```

### 6.3 运行 E2E 测试

#### 6.3.1 一键自动化执行（推荐）

使用自动化脚本，无需手动管理 Mock 环境：

```bash
# 一键启动环境 → 运行所有 E2E 测试 → 收集结果 → 清理
./tests/integration/scripts/run-integration-tests.sh
```

也可单独管理环境：

```bash
# 启动 Mock 环境（MockS3 + MockIdentity）
./tests/integration/scripts/start-integration-env.sh

# 运行单个 E2E 测试
python3 tests/integration/e2e/01-manual-assignment.py

# 停止 Mock 环境
./tests/integration/scripts/stop-integration-env.sh
```

> 详见 [AI 集成测试指南](./ai-integration-test-guide.md)。

#### 6.3.2 环境准备
```bash
# 一键运行 E2E（构建→启动→测试→清理）
./tests/integration/scripts/run-e2e.sh

# 或分步操作：
dotnet build tests/integration/Ruoyu.Study.IntegrationTests.sln --configuration Release
./tests/integration/scripts/start-all.sh --no-build
# ... 运行测试 ...
./tests/integration/scripts/stop-all.sh
```

#### 6.3.2 执行 E2E 测试
- **手动测试**: 参考 [`tests/integration/docs/e2e/`](./e2e/) 目录下的场景文档
- **自动化测试**: 运行 Python 脚本
  ```bash
  python tests/integration/e2e/04-multi-subject-teacher.py
  ```

### 6.4 核心 E2E 测试场景

> **E2E 与 UT 职责划分**：E2E 01-04 的业务逻辑虽已被 UT 覆盖，但 E2E 保留用于验证真实跨服务编排（gRPC 通信、真实 OSS 迁移、真实 DB 状态流转），这是 UT 用 Mock 无法替代的。原 E2E 文档 05/06 仅为文档无脚本且逻辑已被 UT 完整覆盖，已删除。

1. **手动分配**: [01-manual-assignment.md](./e2e/01-manual-assignment.md) — 管理员手动分配 + 教师审核通过
2. **错题拒绝流程**: [02-mistake-rejection.md](./e2e/02-mistake-rejection.md) — 教师退回错题
3. **多图上传**: [03-multi-image-mistake.md](./e2e/03-multi-image-mistake.md) — 多图上传 → 单错题项
4. **多学科教师**: [04-multi-subject-teacher.md](./e2e/04-multi-subject-teacher.md) — 多学科教师筛选

> **参考文档**：[07-doclibrary-jwks-auth.md](./e2e/07-doclibrary-jwks-auth.md) 描述 DocLibrary JWKS 认证流程，该流程已由 UT 覆盖（见下方 2.6 节），此文档保留作为 UT 设计参考。

### 6.5 服务端口参考
| 服务 | 端口 | 说明 |
|------|------|------|
| MockS3 | 8333 | Mock S3 存储服务 |
| MockIdentity | 5020 | JWT 签发 + JWKS 端点（替代真实 Identity） |
| User Portal | 5003 | 学生门户 API |
| Teacher Portal | 5004 | 教师门户 API |
| Student gRPC | 5005 | 学生服务 gRPC |
| Mistake gRPC | 5006 | 错题服务 gRPC |
| Mistake HTTP | 5007 | 错题服务 HTTP API |
| Admin Portal | 5021 | 管理门户 API |

## 7. 测试最佳实践

### 7.1 单元测试原则
- **AAA 模式**: Arrange (准备) → Act (执行) → Assert (断言)
- **测试隔离**: 每个测试独立运行，不依赖其他测试
- **有意义的命名**: 测试方法名应说明测试的场景和预期结果
- **避免过度 Mock**: 只 Mock 外部依赖，保持测试真实性

### 7.2 集成测试要点
- **使用真实数据库**: 使用 TestContainers 或专门的测试数据库
- **数据清理**: 每个测试前确保数据库状态一致
- **测试关键路径**: 重点测试服务间交互的关键路径

### 7.3 E2E 测试重点
- **业务流程**: 测试完整的用户操作流程
- **关键验证点**: 在每个流程步骤设置明确的验证点
- **数据一致性**: 验证跨服务的数据一致性

## 8. 测试维护与演进

### 8.1 测试代码审查
- 测试代码与业务代码同等重要
- 审查测试的可读性、可维护性
- 确保测试覆盖了关键业务逻辑

### 8.2 测试更新策略
- **功能变更**: 同步更新对应测试
- **Bug 修复**: 添加回归测试防止复发
- **重构**: 保持测试行为不变，只调整实现

### 8.3 测试质量指标
- 单元测试覆盖率: 核心业务逻辑 ≥ 80%
- 集成测试: 覆盖所有关键服务接口
- E2E 测试: 覆盖所有核心业务流程
- 测试执行时间: 完整测试套件 ≤ 10 分钟

## 附录

### A. 参考文档
- [E2E 测试场景文档](./e2e/) - E2E 测试详细文档
- [AI 集成测试指南](./ai-integration-test-guide.md) - AI Agent 集成测试自动化执行指南
- [提交前检查规格](./pre-commit-check.md) - 文档、编译、测试、Docker、E2E 检查流程
- 各服务 test 目录下的测试代码
- [系统架构文档](../../docs/architecture.md) - 系统架构文档

### B. 工具安装
```bash
# grpcurl
brew install grpcurl

# .NET SDK
# 从 https://dotnet.microsoft.com/download 安装
```

### C. 故障排除
- 参见各 E2E 测试文档中的 "Common Issues & Fixes" 部分
- 检查服务日志定位问题
- 确保所有依赖服务正常运行
