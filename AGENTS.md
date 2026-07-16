# Agent 规则

## 核心铁律

1. **文档先行**：改代码之前必须先改文档。文档未更新前禁止修改实现代码。
2. **代码为准**：不得编造行为、需求、测试结果或完成状态。
3. **先读后改**：先读 `PROJECT.md`，再读子项目 `docs/`，再读代码，最后修改文件。
4. **同步更新**：行为变化后必须回写对应文档；代码和正式文档必须保持一致。

## 项目结构

Ruoyu.Study 是英语学习平台，微服务架构：

| 层级 | 项目 | 目录 |
|------|------|------|
| **微服务 (7)** | Identity / Student / Mistake / Homework / QuestionBank / Vocabulary / DocLibrary | `src/services/` |
| **BFF 门户 (3)** | User Portal / Teacher Portal / Admin Portal | `src/user_portal/` / `src/teacher_portal/` / `src/admin_portal/` |
| **共享库** | ruoyu.common | `src/ruoyu.common/`（含后端共享库 + 前端共享组件 `frontend/shared/`） |
| **前端** | 各门户 + Identity 管理端 | 各项目下 `frontend/` 或 `admin_frontend/` |

技术栈：.NET 8 + ASP.NET Core / gRPC / EF Core 8 / Vue 3.5 + TypeScript + Vite

各子项目详情见 `PROJECT.md`，每个子项目内部结构见其 `docs/README.md`。

## 开发命令

### 单个后端项目构建

```bash
# 在对应子项目目录下执行
dotnet build <ProjectName>.sln --configuration Release
dotnet test <TestProject>.csproj --configuration Release
```

每个服务有独立 `.sln`（不是单一总 solution），路径见 `PROJECT.md` 入口文件列。

### 前端项目

```bash
cd src/<portal>/frontend
npm install && npm run build   # user_portal 使用 vue-tsc + vite build
npm run dev                     # 开发服务器
```

### 提交前验证

```bash
# 快速验证（编译 + 单元测试，约 2 分钟）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# 含前端构建（约 3 分钟）
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e

# 完整验证（编译 + 测试 + Docker + E2E）
./tests/integration/scripts/pre-commit.sh
```

### E2E 测试

```bash
./tests/integration/scripts/start-all.sh   # 启动 Mock 环境 + 所有服务
python3 tests/integration/e2e/01-manual-assignment.py  # 运行单个测试
```

E2E 测试使用 MockS3 (端口 8333) + MockIdentity，验证码固定为 `666666`。
详见 `tests/integration/docs/README.md`。

### Docker 构建

```bash
# 单个服务构建
./script/build-script/01-identity.build.sh
# 编号 01-31 对应各服务，见 script/build-script/
```

### 基础设施

```bash
./script/env-script/01-postgres/start.sh   # PostgreSQL
# 其他见 script/env-script/
```

部署网络：`ruoyu-net` 桥接网络，所有容器通过容器名解析通信。

## 编码规范要点

### 后端 (.NET 8)

- 文件作用域命名空间，移除未用 `using`
- 异步方法 `Async` 后缀，避免 `async void`
- 注释/日志/异常消息用**英文**；业务域值可用中文
- 只使用稳定版 NuGet 包，禁止浮动版本
- 测试框架：xUnit + Moq/NSubstitute，行为变化须同步补测试
- DocLibrary 特殊：xUnit + Moq + FluentAssertions，Mapster 对象映射，DatabaseInitializer 原生 SQL

### 前端 (Vue 3 + TypeScript)

- 先读目标项目 `frontend/docs/frontend-spec.md`
- 沿用现有 UI 库（admin_portal 用 Element Plus，其他手写 CSS）
- 保持 TypeScript 类型完整，避免 `any`
- 不引入新依赖，先确认项目是否已有类似功能

详见 `.agent/rules/coding-policy.md`。

## 文档规则

- 各子项目 `docs/README.md` 是文档入口
- 正式文档 = `docs/modules/`、`docs/Integration/`、`docs/overview/`、`docs/database/`、`docs/development/`
- `docs/HumanReview.md` = 人工审核留存文件（批复为空 = 禁止改代码）
- 每类事实只保留一个权威位置
- `PROJECT.md` 是仓库级项目事实索引，结构变化时必须同步更新

## 审计规则

- 各项目最终只保留一个人工审核留存文件
- 已解决项必须在本轮内移除
- 旧过程文件触及时收敛到 `HumanReview.md`，收敛后删除旧文件

## Agent 规则与模板

| 路径 | 用途 |
|------|------|
| `.agent/rules/` | 共享规则（基线、文档先行、编码规范、路由规则） |
| `.agent/prompts/` | 任务类型模板（文档生成/功能落地/变更/审查/测试） |
| `.claude/rules/` | Claude Code 会话常驻规则 |
| `.trae/rules/` | Trae 会话常驻规则 |

### Codex 任务路由

Codex 会话开始任务前，先读 `.agent/rules/10-docs-routing.md` 确定任务类型，按其中的路由表读取对应 prompt 模板（`.agent/prompts/`）。涉及后端代码时还需读 `.agent/rules/coding-policy.md`。

Agent 团队定义见 `.claude/agents/` 和 `.trae/agents/`。
