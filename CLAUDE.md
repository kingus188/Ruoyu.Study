# Claude Code — Ruoyu.Study

Ruoyu.Study 是英语学习平台，微服务架构。完整项目结构见 `PROJECT.md`。

## 必读规则

本项目有严格的开发规则，**每次会话必须遵守**：

1. **文档先行**：改代码之前必须先改文档。文档未更新前禁止修改实现代码。
2. **先读后改**：先读 `PROJECT.md`，再读子项目 `docs/`，再读代码，最后修改文件。
3. **代码为准**：不得编造行为、验证结果或完成状态。
4. **同步更新**：行为变化后必须回写对应文档。

详细规则见 `.claude/rules/`（会话常驻加载）和 `.agent/rules/`（按需加载）。

## 项目结构速查

| 层级 | 项目 | 目录 |
|------|------|------|
| 微服务 (7) | Identity / Student / Mistake / Homework / QuestionBank / Vocabulary / DocLibrary | `src/services/` |
| BFF 门户 (3) | User Portal / Teacher Portal / Admin Portal | `src/user_portal/` / `src/teacher_portal/` / `src/admin_portal/` |
| 共享库 | ruoyu.common | `src/ruoyu.common/`（含后端共享库 + 前端共享组件 `frontend/shared/`） |
| 前端 | 各门户 + Identity 管理端 | 各项目下 `frontend/` 或 `admin_frontend/` |

技术栈：.NET 8 + ASP.NET Core / gRPC / EF Core 8 / Vue 3.5 + TypeScript + Vite

## 开发命令速查

```bash
# 单个后端项目构建（在对应子项目目录下）
dotnet build <ProjectName>.sln --configuration Release
dotnet test <TestProject>.csproj --configuration Release

# 前端
cd src/<portal>/frontend && npm install && npm run build

# 提交前验证
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# Docker 构建
./script/build-script/01-identity.build.sh
```

## 文档规则

- 各子项目 `docs/README.md` 是文档入口
- 正式文档 = `docs/modules/`、`docs/Integration/`、`docs/overview/`、`docs/database/`、`docs/development/`
- `docs/HumanReview.md` = 人工审核留存文件（批复为空 = 禁止改代码）
- `PROJECT.md` 是仓库级项目事实索引，结构变化时必须同步更新

## Agent 配置索引

| 路径 | 用途 |
|------|------|
| `AGENTS.md` | 仓库级 Agent 规则（核心铁律、项目结构、开发命令、编码规范） |
| `.claude/rules/` | Claude Code 会话常驻规则（基线、路由、审计） |
| `.agent/rules/` | 共享规则库（按需加载，含编码规范、Docker 最佳实践等） |
| `.agent/prompts/` | 任务类型模板（文档生成/功能落地/变更/审查/测试） |
| `.claude/agents/` | Agent 团队定义（code-reviewer、test-writer 等） |
