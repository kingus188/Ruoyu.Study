# 集成测试基础设施

`tests/integration/` contains .NET test infrastructure and mock services.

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
│   └── docker-check.sh           # Dockerfile syntax checks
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

Studia runs its service and database tests in [provider CI](https://github.com/philfanzhou/Studia/actions/workflows/ci.yml).

Mistake provider suite（真实入库/目标/退回/交接测试与 `MistakeConsumerHostModesTests`）已随仓内 Mistake 服务退役删除（ADR-0031）；其能力覆盖现由外部仓库 Emenda 的继承测试承担。本仓库保留共享 BFF consumer 套件（`Ruoyu.Study.MistakeBff.HttpClients.Tests`、`MistakeReviewBff.Shared.Tests`、`MistakeUploadBff.Shared.Tests` 与两 Portal 的 `MistakePortalBoundaryTests`），它们以 Mock/fixture 校验消费方行为，不依赖 provider Host。

连续门户切换的真实提供方/两 BFF/生产前端本机验收入口见[前端测试说明](../../frontend/README.md#continuous-portal-switching)。

已部署 StructaDoc 公共 layout 端点的可复现冒烟（活云检查，非自动化套件）见 Emenda 仓库的 StructaDoc 集成文档（消费方为外部仓库 Emenda，ADR-0031）。

The [learning handoff rehearsal](https://github.com/philfanzhou/Studia/blob/main/tests/integration/scripts/learning-handoff-rehearsal.py) exercises real Student and Lexarbor HTTP hosts with isolated databases named `learning_source_fixture` and `learning_target_fixture`. It uses synthetic learners, the operator DSNs, a fixture learning key and the service roots supplied in `STUDENT_FIXTURE_URL` and `LEXARBOR_FIXTURE_URL`.

## Single-unit practice

Run the [live mobile check](../scripts/unit-practice-live.sh) from the repository root. Supply a Lexarbor image with the `/api/vocabulary-books/unit-practice` catalog route and unit practice modes ([Lexarbor PR #440](https://github.com/philfanzhou/Lexarbor/pull/440), merged as `59c954fd`). Install the User Portal frontend dependencies and make Playwright with Chromium available to Node. The script also uses Docker, the .NET 10 SDK, curl, jq and OpenSSL.

```sh
STUDIA_TEST_IMAGE="$studia_image" LEXARBOR_TEST_IMAGE="$practice_image" ./tests/integration/scripts/unit-practice-live.sh
```

The runner builds the production frontend, Portal and identity fixture and runs the selected Studia image, starts isolated PostgreSQL databases, and seeds a synthetic textbook with two populated units and one empty unit. The local identity fixture issues a signed token for a mapped student. The browser reaches the real BFF, Student and Lexarbor over HTTP, including catalog lookup, single-unit selection, replaying a submission, restoring progress after a page reload, first-pass scoring, notebook persistence, correction, and replacing a session. The seeded book has too few words for choice distractors, so the check also confirms that a choice session falls back to spelling and that a mixed session asks fill-in-letter questions. Fixture containers, database volumes and the network are removed on exit.
