# 集成测试基础设施

`tests/integration/` 保存 .NET 集成测试所需的 Mock 服务和测试基础设施；它不再承载生产同构环境的 E2E case。

## 目录结构

```
tests/integration/
├── docs/                         # 本目录文档
├── fixtures/                     # 可复用测试图片
├── src/
│   ├── Ruoyu.Study.MockIdentity/ # 集成测试用 JWT Mock
│   ├── Ruoyu.Study.MockS3Server/ # 集成测试用 S3 Mock
│   └── Ruoyu.Study.TestInfrastructure/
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
