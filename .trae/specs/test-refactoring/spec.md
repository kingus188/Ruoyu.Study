# 测试体系重构 Spec：testcode → 集成测试 + UT 补齐

## Why

当前 `testcode` 目录名含义模糊，内部 E2E 测试依赖全部 7+ 服务运行，环境搭建门槛高。大量业务逻辑仅在 E2E 中间接覆盖，缺少单元测试保护。需要将可 UT 覆盖的逻辑下沉为 UT，集成测试通过 Mock 服务降低环境依赖，并编写自动化脚本指导 AI 执行集成测试。

## What Changes

- **重命名** `testcode/` → `tests/integration/`，更新所有内部引用
- **新增共享测试基础设施项目** `Ruoyu.Study.Testing`，提取跨项目重复的 Mock 工具
- **新增 Mock Identity 服务**，用固定用户名密码签发 JWT，替代真实 Identity 服务
- **E2E 测试逻辑下沉为 UT**：将当前仅在 E2E 中覆盖的业务逻辑提取为各服务的单元测试
- **集成测试 Mock 化**：E2E 测试改为使用 Mock 服务替代真实 PostgreSQL/Identity，降低环境要求
- **新增自动化脚本和文档**：指导 AI 执行集成测试的完整流程
- **删除** `MockDbServer`（用 SQLite InMemory / EF Core InMemory 替代）
- **保留** `MockS3Server`（S3 协议复杂，InMemory 替代不够真实）

## Impact

- Affected code: `testcode/` 全部文件、各服务 `test/` 目录、`Ruoyu.Study.TestInfrastructure` 项目
- Affected scripts: `testcode/scripts/` 全部脚本
- Affected docs: `testcode/docs/` 全部文档
- **BREAKING**: `testcode/` 目录路径变更，所有引用需更新

## ADDED Requirements

### Requirement: 共享测试基础设施项目 Ruoyu.Study.Testing

系统 SHALL 提供共享测试基础设施项目 `Ruoyu.Study.Testing`，集中管理跨项目重复的测试工具。

#### Scenario: 使用 GrpcMockHelper
- **WHEN** 测试项目需要 Mock gRPC 客户端的 AsyncUnaryCall
- **THEN** 可直接使用 `GrpcMockHelper.CreateAsyncUnaryCall<TResponse>(response)` 而非重复构造

#### Scenario: 使用 TestServerCallContext
- **WHEN** 测试项目需要 gRPC ServerCallContext
- **THEN** 可直接使用 `TestServerCallContextHelper.Create()` 而非各自实现

#### Scenario: 使用 TestJwtHelper
- **WHEN** 测试项目需要生成测试 JWT
- **THEN** 可使用 `TestJwtHelper.GenerateToken(claims)` 生成固定密钥签名的有效 JWT

### Requirement: Mock Identity 服务

系统 SHALL 提供 Mock Identity 服务，替代真实 Identity 服务用于集成测试。

#### Scenario: 管理员登录
- **WHEN** 使用固定管理员用户名 `admin` 和密码 `admin123` 调用登录接口
- **THEN** 返回有效的 JWT token，包含 `role=admin` claim

#### Scenario: 学生/教师登录
- **WHEN** 使用任意手机号调用 SMS 登录接口
- **THEN** 返回有效的 JWT token，包含 `role=student` 或 `role=teacher` claim，无需真实短信验证码

#### Scenario: JWKS 发现
- **WHEN** 请求 `/.well-known/jwks.json`
- **THEN** 返回与签发 JWT 相同密钥的公钥，使其他服务可验证 token

### Requirement: E2E 业务逻辑下沉为 UT

当前 E2E 测试中间接覆盖的业务逻辑 SHALL 提取为各服务的单元测试。

#### Scenario: Admin Portal 分配逻辑 UT
- **WHEN** 运行 Admin Portal 单元测试
- **THEN** 覆盖 assignment 解析、imageIndices 边界校验、remainingImageCount 计算等逻辑

#### Scenario: Teacher Portal 审核编排 UT
- **WHEN** 运行 Teacher Portal 单元测试
- **THEN** 覆盖审核+完成审核的编排逻辑、多学科筛选查询

#### Scenario: Student gRPC Service 参数校验 UT
- **WHEN** 运行 Student 单元测试
- **THEN** 覆盖 UploadImagesByPaths 的参数校验和编排逻辑

#### Scenario: 图片迁移路径计算 UT
- **WHEN** 运行图片迁移路径计算测试
- **THEN** 覆盖 `uploads/` → `mistakes/` 的路径替换规则

#### Scenario: 上传记录状态机 UT
- **WHEN** 运行上传记录状态测试
- **THEN** 覆盖 Pending→Uploaded→UnderReview→Completed/Returned 的合法转换和非法转换

### Requirement: 集成测试 Mock 化

集成测试 SHALL 使用 Mock 服务替代真实外部依赖，降低环境要求。

#### Scenario: 数据库 Mock
- **WHEN** 运行集成测试
- **THEN** 使用 SQLite InMemory 替代真实 PostgreSQL，无需安装数据库

#### Scenario: Identity Mock
- **WHEN** 运行集成测试
- **THEN** 使用 Mock Identity 服务替代真实 Identity 服务

#### Scenario: OSS Mock
- **WHEN** 运行集成测试
- **THEN** 使用 MockS3Server 或 LocalFileOssService 替代真实 MinIO/S3

### Requirement: 自动化集成测试脚本

系统 SHALL 提供自动化脚本，指导 AI 执行集成测试的完整流程。

#### Scenario: 一键启动集成测试环境
- **WHEN** 执行 `start-integration-env.sh`
- **THEN** 自动启动 MockS3Server + MockIdentity + 待测服务，等待健康检查通过

#### Scenario: 一键运行集成测试
- **WHEN** 执行 `run-integration-tests.sh`
- **THEN** 自动启动环境 → 运行测试 → 收集结果 → 清理环境

#### Scenario: AI 集成测试指南
- **WHEN** AI 读取集成测试文档
- **THEN** 能理解完整的测试流程、Mock 服务配置、数据准备、断言方式

## MODIFIED Requirements

### Requirement: testcode 目录重命名

`testcode/` 目录 SHALL 重命名为 `tests/integration/`，所有内部引用同步更新。

- 目录结构保持不变，仅路径变更
- 文档中的路径引用同步更新
- 脚本中的路径引用同步更新

### Requirement: 删除 MockDbServer

`MockDbServer` SHALL 被删除，其功能由以下方案替代：

- **UT 场景**：使用 EF Core InMemory 或 SQLite InMemory（各服务已有此模式）
- **集成测试场景**：使用 SQLite InMemory 文件模式（`DataSource=test.db`），提供持久化但无需安装 PostgreSQL

**Reason**: MockDbServer 的简化 SQL 解析器不支持 JOIN/子查询/GROUP BY，与真实 PostgreSQL 行为差异大，维护成本高且不可靠。EF Core InMemory + SQLite InMemory 已能覆盖所有测试需求。

**Migration**: 集成测试中所有 `mockdb_*` 调用改为直接使用 EF Core DbContext 操作，E2E 测试中的 DB 验证改为通过 gRPC/HTTP 接口查询而非直接查库。

## REMOVED Requirements

### Requirement: MockDbServer

**Reason**: 用 EF Core InMemory / SQLite InMemory 替代，更接近真实行为且零维护成本。

**Migration**: 见上方 MODIFIED Requirements 中的迁移方案。
