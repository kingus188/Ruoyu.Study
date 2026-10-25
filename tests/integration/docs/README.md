# 集成测试基础设施

`tests/integration/` 保存 .NET 集成测试所需的 Mock 服务、真实 Mistake 跨域 provider 测试和测试基础设施；它不再承载生产同构环境的 E2E case。

## 目录结构

```
tests/integration/
├── docs/                         # 本目录文档
├── fixtures/                     # 可复用测试图片
├── src/
│   ├── Ruoyu.Study.MockIdentity/ # 集成测试用 JWT Mock
│   ├── Ruoyu.Study.MockS3Server/ # 集成测试用 S3 Mock
│   ├── Ruoyu.Study.TestInfrastructure/
│   └── Ruoyu.Study.Mistake.Provider.Tests/ # 真实 Student HTTPS/PG/S3 联合验证及 Portal consumer 模式
├── scripts/
│   ├── pre-commit.sh             # 文档、编译、UT、Docker 检查入口
│   ├── docker-check.sh           # Dockerfile 语法检查
│   └── ops/cleanup-legacy-data.sh
└── Ruoyu.Study.IntegrationTests.sln
```

## 测试职责

- 单元测试：验证类、领域服务、控制器和状态机，使用 Mock/InMemory 隔离外部依赖。
- 集成测试：验证 WebHost、数据库访问、HTTP/gRPC 适配和 OSS 测试替身。
- E2E：位于 [`tests/e2e/`](../../e2e/)，直接访问已经部署的生产同构测试环境；运行方式见 [`tests/e2e/README.md`](../../e2e/README.md)。

E2E 不会由本目录脚本自动启动或停止服务，也不会为了测试清空共享测试数据库。

## 常用验证

```bash
# 仅构建集成测试基础设施
dotnet build tests/integration/Ruoyu.Study.IntegrationTests.sln --configuration Release

# 编译 + UT（不运行远程 E2E）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e
```

Student 普通测试与三个 HTTP 性能方法按四个独立进程顺序执行，并校验实际测试记录；`--skip-integration` 不省略这些组。分组、覆盖计数与轻量 runner 回归命令见[提交前检查规格](./pre-commit-check.md#student-http-性能进程边界)。

Mistake provider suite 保留原真实入库/目标/退回/交接测试；portable core 留在 Mistake Service.Tests。`MistakeConsumerHostModesTests` 及 BFF consumer alias 位于 provider，保留三个 strict/resource 组合与原测试名称、真实生产者/客户端断言，复用 core 内部 Host fixture。provider 不随最小包导出，但在 pre-commit 原 UNIT 阶段强制执行，--skip-integration 不省略它。只使用任务自有 PG15/S3 与正常 TLS；变量及失败/恢复矩阵见 [SourceIntake](../../../src/services/ruoyu.mistake/docs/modules/SourceIntake.md) 及其相邻能力入口。provider 使用独立 test-only BaseOutputPath 与 core 同层，以不改共享内部 RunHostAsync 的源码方式定位真实 Host；两套输出独立，原测试 namespace/ID/断言不变。

连续门户切换的真实提供方/三 BFF/生产前端本机验收入口见[前端测试说明](../../frontend/README.md#continuous-portal-switching)。

已部署 StructaDoc 公共 layout 端点的可复现冒烟（活云检查，非自动化套件）见 [StructaDoc 集成文档](../../../src/services/ruoyu.mistake/docs/Integration/StructaDoc.md#已部署端点冒烟)。
