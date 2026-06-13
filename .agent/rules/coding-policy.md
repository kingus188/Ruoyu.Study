# 编码共享规范

本文件是仓库级共享编码规范。分为后端 (.NET) 和前端 (Vue/TypeScript) 两部分。

---

# 第一部分：后端 (.NET)

## 1. 适用范围

- 适用于所有 `*.cs`、`*.csproj`、`*.sln`、`Directory.Build.props`、`Directory.Packages.props` 及相关测试项目。
- 当任务涉及 .NET 代码时，agent 必须先读本部分。
- 若项目存在更严格的补充规则，在遵循本文件基础上继续遵循。

## 2. 目标框架与版本约束

- 最高支持版本为 **.NET 8.0**。
- 纯类库优先 `netstandard2.0` 或 `netstandard2.1`；可执行项目使用 `net8.0`。
- 禁止新增 `.NET 6.0`、`.NET 5.0`、`.NET Framework 4.x`。
- 所有项目默认：`<LangVersion>latest</LangVersion>`、`<Nullable>enable</Nullable>`。

## 3. NuGet 依赖规则

- 只使用稳定版包。禁止浮动版本（`8.0.*`）或版本范围。
- 添加 `PackageReference` 前先检查传递依赖。
- 核查命令：`dotnet list package --include-transitive --outdated`

## 4. C# 编码规则

### 4.1 基础风格
- 必须使用**文件作用域命名空间**。移除未使用的 `using`。
- 一个文件一个主类型，文件名与主类型名一致。
- 修改代码时沿用项目现有风格和目录结构。

### 4.2 注释、日志与字符串
- 注释、日志、异常消息、调试输出必须使用**英文**。
- 真实业务数据、持久化域值、外部协议固定值可保留中文。

### 4.3 异步与可空
- 异步方法必须 `Async` 后缀。避免 `async void`。
- 默认使用 `Task`；库代码考虑 `ConfigureAwait(false)`。
- 正确处理可空引用，避免滥用 `!`。

## 5. 测试与构建

- 行为变化、修复、校验变化应同步补测试。
- 沿用项目现有测试框架（xUnit/NUnit + Moq/NSubstitute）。
- 关键业务逻辑必须有单元测试覆盖。
- 交付前：构建成功 + 测试通过 + 无编译警告。

## 6. 设计偏好

- 优先稳定、已验证的技术栈。最低可行依赖和最低可行目标框架。
- `<ProjectReference>` 引用，避免循环依赖和跨层反向引用。

## 7. 项目补充规则

### 7.1 `src/services/ruoyu.student`
- 类名和文件名简短，避免重复模块名前缀。
- 可见性：`private` > `internal` > `public`。单一职责。

### 7.2 `src/services/ruoyu.docretrieval`
- 测试框架：`xUnit + Moq + FluentAssertions`；对象映射：`Mapster`
- 数据库初始化：`DatabaseInitializer` 原生 SQL，不用 EF Core Migration
- 错误码前缀：`DOCRETRIEVAL_`；域值常量可保留中文

---

# 第二部分：前端 (Vue/TypeScript)

## 8. 适用范围

- 适用于 `*.vue`、`*.ts`、`*.tsx`、`*.js`、`*.jsx`、`*.css`、`*.scss`、`*.html` 及前端配置文件。
- 当任务涉及前端代码时，agent 必须先读本部分，再读目标项目的 `frontend/docs/frontend-spec.md`。

## 9. 技术栈总览

| 前端项目 | 框架 | UI 库 | HTTP | 构建 |
|----------|------|-------|------|------|
| admin_portal | Vue 3 + TS | Element Plus | Axios | Vite |
| teacher_portal | Vue 3 + TS | 纯手写 CSS | 原生 fetch | Vite |
| user_portal | Vue 3 + TS | — | — | Vite |
| QuantumZhou.Identity | Vue 3 + TS | — | — | Vite |

## 10. 编码约定

- **先读项目 spec**：每个前端项目的 `frontend/docs/frontend-spec.md` 是第一事实源
- **沿用现有技术栈**：不擅自引入新 UI 库、构建工具、状态管理方案
- **组件风格一致**：与项目现有组件写法、目录结构、命名保持一致
- **API 调用**：沿用项目已有 HTTP 客户端和错误处理模式
- **TypeScript**：保持类型完整，避免 `any` 滥用
- **不引入新依赖**：添加 npm 包前确认项目是否已有类似依赖

---

# 第三部分：通用

## 11. 使用要求

- 各项目 `docs/overview/README.md` 可链接到本文件，不复制副本。
- 共享规范变化只在本文件更新。
- 项目额外规则优先在本文件追加，不到项目目录内复制完整规范。
