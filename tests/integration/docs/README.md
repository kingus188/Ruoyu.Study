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

Mistake provider suite（真实入库/目标/退回/交接测试与 `MistakeConsumerHostModesTests`）已随仓内 Mistake 服务退役删除（ADR-0031）；其能力覆盖现由外部仓库 Emenda 的继承测试承担。本仓库保留共享 BFF consumer 套件（`Ruoyu.Study.MistakeBff.HttpClients.Tests`、`MistakeReviewBff.Shared.Tests`、`MistakeUploadBff.Shared.Tests` 与三 Portal 的 `MistakePortalBoundaryTests`），它们以 Mock/fixture 校验消费方行为，不依赖 provider Host。

连续门户切换的真实提供方/三 BFF/生产前端本机验收入口见[前端测试说明](../../frontend/README.md#continuous-portal-switching)。

已部署 StructaDoc 公共 layout 端点的可复现冒烟（活云检查，非自动化套件）见 Emenda 仓库的 StructaDoc 集成文档（消费方为外部仓库 Emenda，ADR-0031）。
