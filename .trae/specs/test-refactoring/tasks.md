# Tasks

## 阶段 1：共享测试基础设施

- [x] Task 1.1: 创建 `Ruoyu.Study.Testing` 共享测试项目
  - [x] 创建 `src/services/ruoyu.common/test/Ruoyu.Study.Testing/` 项目，目标框架 net8.0
  - [x] 添加依赖：xUnit、Moq、Grpc.Core.Testing、Microsoft.AspNetCore.Mvc.Testing
  - [x] 将 `user_portal/test/WebApi.Tests/GrpcMockHelper.cs` 迁移至此，改为 public
  - [x] 将 `student/test/TestServerCallContext.cs` 统一迁移至此，合并 Identity/Mistake 的不同实现
  - [x] 新增 `TestJwtHelper`：用固定 RSA 密钥生成/验证测试 JWT
  - [x] 新增 `TestAuthHandler`：统一认证替换 Handler
  - [x] 新增 `CustomWebApplicationFactory<TProgram>` 基类：封装 gRPC 客户端替换 + 认证替换 + SQLite InMemory DB 配置
  - [x] 新增 `SqliteTestBase<TDbContext>`：封装 SQLite InMemory 连接管理

- [x] Task 1.2: 创建 Mock Identity 服务
  - [x] 创建 `tests/integration/src/Ruoyu.Study.MockIdentity/` 项目
  - [x] 实现最小 HTTP API：`POST /api/auth/login`（用户名密码登录）、`POST /api/auth/sms-login`（SMS 登录，固定验证码 123456）
  - [x] 使用与 `TestJwtHelper` 相同的 RSA 密钥签发 JWT
  - [x] 实现 `GET /.well-known/jwks.json` 端点，返回公钥
  - [x] 预置固定测试用户：admin/admin123(role=admin)、student/任意(role=student)、teacher/任意(role=teacher)
  - [x] 端口可配置，默认 5020

## 阶段 2：E2E 业务逻辑下沉为 UT

- [x] Task 2.1: Admin Portal 分配逻辑 UT
  - [x] 在 `admin_portal/test/Admin.WebApi.Tests/` 新增 `AssignmentControllerTests.cs`
  - [x] 覆盖：assignment 解析（imageIndices 边界、空列表、重复索引）、remainingImageCount 计算、分配状态校验
  - [x] 引用 `Ruoyu.Study.Testing` 使用 `GrpcMockHelper`

- [x] Task 2.2: Teacher Portal 审核编排 UT
  - [x] 在 `teacher_portal/test/TeacherWebApi.Tests/` 新增 `ReviewControllerTests.cs`
  - [x] 覆盖：审核+完成审核编排逻辑、多学科筛选查询参数校验
  - [x] 引用 `Ruoyu.Study.Testing` 使用 `GrpcMockHelper`

- [x] Task 2.3: Student gRPC Service 参数校验 UT
  - [x] 在 `student/test/` 新增 `UploadImagesByPathsTests.cs`
  - [x] 覆盖：空路径列表、无效 objectPath、OSS 上传失败回滚、指纹去重逻辑

- [x] Task 2.4: 图片迁移路径计算 UT
  - [x] 在 `mistake/test/Ruoyu.Study.Mistake.Service.Tests/` 新增 `ImagePathMappingTests.cs`
  - [x] 覆盖：`uploads/2025/06/abc.jpg` → `mistakes/2025/06/abc.jpg`、路径去重、特殊字符处理

- [x] Task 2.5: 上传记录状态机 UT
  - [x] 在 `student/test/` 新增 `UploadRecordStateTests.cs`
  - [x] 覆盖：Pending→Uploaded→UnderReview→Completed 合法转换、非法转换抛异常、Returned 状态流转

## 阶段 3：集成测试 Mock 化

- [x] Task 3.1: 重命名 `testcode/` → `tests/integration/`
  - [x] 移动目录
  - [x] 更新 `.gitignore` 中的路径引用
  - [x] 更新 `docs/` 中所有路径引用
  - [x] 更新 `scripts/` 中所有路径引用
  - [x] 更新 `e2e/lib/test_helpers.py` 中的路径引用

- [x] Task 3.2: 删除 MockDbServer
  - [x] 删除 `tests/integration/src/Ruoyu.Study.MockDbServer/` 目录
  - [x] 从 `start-all.sh` 中移除 MockDbServer 启动
  - [x] 从 `test_helpers.py` 中移除 `mockdb_*` 函数和 `USE_MOCK_DB` 逻辑
  - [x] E2E 测试中的 DB 验证改为通过 gRPC/HTTP 接口查询

- [x] Task 3.3: 改造 E2E 测试使用 Mock 服务
  - [x] 修改 `start-all.sh`：启动 MockIdentity 替代真实 Identity，启动 MockS3Server，不再需要 PostgreSQL
  - [x] 修改 `test_helpers.py`：移除 `psql_*` 函数，改为 gRPC 接口查询；简化认证逻辑
  - [x] 修改各 E2E 测试脚本：将 DB 验证替换为 API 验证

- [x] Task 3.4: 改造 LocalFileOssService
  - [x] 保留 `tests/integration/src/Ruoyu.Study.TestInfrastructure/LocalFileOssService.cs`
  - [x] 确认 `Ruoyu.Study.TestInfrastructure.csproj` 引用正确

## 阶段 4：自动化脚本和文档

- [x] Task 4.1: 编写集成测试自动化脚本
  - [x] `tests/integration/scripts/start-integration-env.sh`：一键启动 MockS3 + MockIdentity + 待测服务，带健康检查等待
  - [x] `tests/integration/scripts/run-integration-tests.sh`：启动环境 → 运行 E2E → 收集结果 → 清理
  - [x] `tests/integration/scripts/stop-integration-env.sh`：停止所有测试服务

- [x] Task 4.2: 编写 AI 集成测试指南
  - [x] 更新 `tests/integration/docs/README.md`：完整的目录结构、环境要求、快速开始
  - [x] 更新 `tests/integration/docs/testing-strategy.md`：反映新的 UT/集成/E2E 三层策略
  - [x] 新增 `tests/integration/docs/ai-integration-test-guide.md`：AI 自动化集成测试指南

# Task Dependencies

- Task 1.1 → Task 1.2（MockIdentity 使用 TestJwtHelper 的密钥）
- Task 1.1 → Task 2.1~2.5（UT 使用共享测试工具）
- Task 1.2 → Task 3.3（E2E 使用 MockIdentity）
- Task 3.1 → Task 3.2~3.4（先重命名再改造）
- Task 3.2 + Task 3.3 → Task 4.1（脚本依赖 Mock 服务就绪）
- Task 4.1 → Task 4.2（文档依赖脚本完成）
