# Checklist

## 阶段 1：共享测试基础设施

- [x] `Ruoyu.Study.Testing` 项目创建并可编译
- [x] `GrpcMockHelper.CreateAsyncUnaryCall<T>()` 可正常使用
- [x] `TestServerCallContextHelper.Create()` 可正常使用
- [x] `TestJwtHelper.GenerateToken()` 生成的 JWT 可被其他服务验证
- [x] `TestAuthHandler` 可替换真实认证中间件
- [x] `CustomWebApplicationFactory<TProgram>` 基类可正确配置 gRPC 客户端替换 + 认证替换
- [x] `SqliteTestBase<TDbContext>` 可正确创建/销毁 SQLite InMemory 数据库
- [x] Mock Identity 服务可启动并响应登录请求
- [x] Mock Identity 返回的 JWT 可被其他服务通过 JWKS 端点验证
- [x] Mock Identity 预置用户（admin/student/teacher）均可登录

## 阶段 2：E2E 业务逻辑下沉为 UT

- [x] Admin Portal 分配逻辑 UT 全部通过（10 个测试）
- [x] Teacher Portal 审核编排 UT 全部通过（12 个测试）
- [x] Student gRPC Service 参数校验 UT 全部通过（6 个测试）
- [x] 图片迁移路径计算 UT 全部通过（13 个测试）
- [x] 上传记录状态机 UT 全部通过（16 个测试）
- [x] 新增 UT 不依赖任何外部服务（数据库使用 InMemory/SQLite InMemory）

## 阶段 3：集成测试 Mock 化

- [x] `testcode/` 已重命名为 `tests/integration/`
- [x] 所有文档和脚本中的路径引用已更新
- [x] MockDbServer 已删除
- [x] `start-all.sh` 不再启动 MockDbServer 和真实 Identity
- [x] `test_helpers.py` 中无 `mockdb_*` 函数和 `USE_MOCK_DB` 逻辑
- [x] `test_helpers.py` 中无 `psql_*` 直接查库函数
- [x] E2E 测试的 DB 验证改为通过 gRPC/HTTP 接口查询
- [x] E2E 测试使用 MockIdentity 认证
- [x] E2E 测试使用 MockS3Server 存储
- [x] 所有 E2E 测试可在无 PostgreSQL/MinIO/Identity 的环境下运行

## 阶段 4：自动化脚本和文档

- [x] `start-integration-env.sh` 可一键启动所有 Mock 服务和待测服务
- [x] `run-integration-tests.sh` 可一键运行完整集成测试流程
- [x] `stop-integration-env.sh` 可一键停止所有测试服务
- [x] `README.md` 反映新的目录结构和环境要求
- [x] `testing-strategy.md` 反映新的三层测试策略
- [x] `ai-integration-test-guide.md` 包含完整的 AI 自动化测试指南
- [x] AI 读取指南后可独立执行集成测试
