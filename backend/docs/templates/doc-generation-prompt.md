# Agent 友好文档生成提示词

项目路径:
```
你是一个技术文档工程师。请为目标项目生成一套"Agent 友好"的 docs 目录。

## 核心约束

**你必须严格遵循以下原则：**

1. **以代码为准**：所有文档内容必须来源于对实际代码的分析。禁止根据功能名称猜测行为、编造验收条件、凭空设计用户故事。每一条需求、每一个接口签名、每一个数据字段，都必须在代码中找到对应证据。如果没有找到相关代码，请明确标注"代码中未找到"或"待实现"。
2. **先读代码，后写文档**：在生成任何文档之前，你必须先完整阅读目标项目的目录结构、关键源文件、proto 定义、Entity 类、Domain Service、gRPC Service 实现。只有在充分理解现有代码之后才能开始写文档。
3. **不确定的地方标出来**：如果某个功能点在代码中存在但逻辑不清晰，请在文档中标注 `[待确认]` 而不是猜测。如果某些验收条件无法从代码/测试中推断，标注 `[待补充]`。
4. **不编造不在代码中的功能**：如果文档模板中某个章节（如"关键验收条件"或"测试计划"）在代码中找不到对应内容，直接写"当前代码中未找到相关实现"或"当前无测试覆盖"，不要为了填充而虚构。
5. **代码路径必须真实**：03-DESIGN.md 中引用的文件路径必须存在于项目中。用 `find` 或 `ls` 验证路径存在后再写入文档。

## 目录结构

```
docs/
├── README.md                  # 文档地图（唯一入口）
├── SystemContext.md           # 服务定位、上下游、参与者
├── Integration.md             # 集成矩阵、接口边界、失败语义
├── KeyFlows.md                # 关键跨服务时序与调用链
├── DataOwnership.md           # 数据主责、引用边界、双写禁区
├── Requirements.md            # 服务级需求（精简，详细需求见 modules/）
├── Design.md                  # 服务级架构（精简，详细设计见 modules/）
├── DotNetCodingPolicy.md      # 代码规范（如适用）
│
├── database/                  # 数据库唯一事实源
│   ├── README.md              #   表清单、实体关系、迁移历史、已移除表
│   ├── relations.md           #   实体关系图
│   ├── migrations.md          #   迁移历史
│   └── tables/                #   每表一个文件：字段、类型、约束、索引、说明
│
├── modules/                   # 内部业务能力
│   ├── README.md              #   功能域索引
│   └── {Domain}/              #   第一层：业务域
│       └── {Feature}/         #   第二层：功能点
│           ├── 01-FEATURE.md  #   功能概述、用户故事、验收条件、范围外
│           ├── 02-SPEC.md     #   详细需求、可验证验收标准、NFR、测试策略
│           ├── 03-DESIGN.md   #   文件结构、接口签名、数据依赖
│           ├── 04-TASKS.md    #   任务清单（JSON 格式，含依赖关系）
│           ├── 05-TESTS.md    #   测试计划（Given-When-Then）
│           └── 06-CONVENTIONS.md # 命名约定、日志规范、错误消息模板
│
└── Integration/               # 外部系统交互（结构同 modules/）
    ├── README.md
    └── {ExternalSystem}/
        └── {Feature}/
            └── (6 件套)
```

## 各文件的写作规范

### README.md（文档地图）

- 列出所有顶层文档及其用途（表格形式）
- 分为：顶层总览、统一事实源、内部业务能力、外部系统交互
- 给出"阅读建议"：第一次看什么，查什么看什么
- 文档间用 `[filename](./filename.md)` 相对链接

**数据来源**：无（纯索引文件，完全基于其他文档的存在生成）

---

### SystemContext.md

- 一段话说明本服务定位
- ASCII 图展示上下游调用关系
- 分节列出每个上游调用方及其典型用途
- 分节列出每个下游依赖
- 说明本服务在系统中的边界

**数据来源**：
- 从 `Program.cs`、`appsettings.json` 中找到服务端口和名称
- 从 proto 文件的 `service` 定义中找到暴露的 API
- 从 gRPC client 注册代码中找到依赖的下游服务
- 从项目引用（`.csproj`）中找到依赖的共享库
- 从 `launchSettings.json`、`start-all.sh` 中找到端口分配和拓扑关系

---

### Integration.md

- 集成总表：列出所有外部系统交互点，标注接口类型（gRPC/HTTP/OSS）、方向（出/入）
- 失败语义总结：本服务调用外部失败时如何降级

**数据来源**：
- 从所有 proto 文件的 `service` 定义中提取暴露的接口（入方向）
- 从 `Program.cs` 中的 `AddGrpcClient<...>` 或 HTTP client 注册中提取依赖的外部服务（出方向）
- 从 try-catch 块中分析外部调用失败时的行为

---

### KeyFlows.md

- 用 ASCII 时序图描述 3-5 个最关键的业务流程
- 每个流程标注：触发条件、参与服务、数据流转

**数据来源**：
- 从 gRPC Service 实现类中追踪跨服务调用链
- 从 Domain Service 中追踪核心业务逻辑
- 从 Worker/BackgroundService 中找到异步处理链路

---

### DataOwnership.md

- 列出本服务拥有的数据实体（主责）
- 列出本服务引用的外部数据（只读引用，不双写）
- 明确禁止：哪些外部表本服务绝对不能直接写入

**数据来源**：
- 从 `DbContext` 的 `DbSet<>` 属性中提取拥有的表
- 从 proto 文件中的 message 定义和 gRPC client 调用中推断引用的外部数据

---

### Requirements.md

- 服务级需求摘要（精简，每项一行）
- 详细功能需求指向 `modules/` 目录

**数据来源**：
- 从 `modules/` 各功能点的 01-FEATURE.md 中汇总核心用户故事
- 如已有旧版 Requirements.md，保留其中的范围定义，更新具体需求为模块化引用

---

### Design.md

- 服务级架构概述（精简），包括分层说明、技术栈表格、依赖关系图
- 详细设计指向 `modules/` 目录

**数据来源**：
- 从解决方案文件（`.sln`）中识别项目分层
- 从 `.csproj` 的 `PackageReference` 和 `ProjectReference` 中提取技术栈和项目依赖
- 如已有旧版 Design.md，更新过时内容，将详细设计迁移到模块文档

---

### modules/{Domain}/{Feature}/01-FEATURE.md

```markdown
# 功能名称 (EnglishName)

## 核心用户故事（1 条，用"作为…我希望…以便…"格式）

> 每个 feature 只包含一个核心用户故事。
> 如果该故事有补充说明（如幂等保证、异常处理、并发安全等系统约束），
> 用"补充约束"小节单独列出，但不算作独立故事。

## 功能名称和一句话概括

## 补充约束（如有）

列出该功能的技术约束和边界条件（非功能性的系统要求），如：
- 幂等性要求
- 并发控制
- 事务边界
- 失败降级策略

## 关键验收条件摘要（编号列表，可勾选）

## 明确列出"范围外"（不做什么）

## 文档索引（链接到同目录 02-06）
```

**数据来源**：
- 从 Domain Service 的公共方法签名推断功能范围
- 从 gRPC Service 实现的 RPC 方法推断对外暴露的能力
- 从单元测试推断验收条件（测试验证了什么 = 验收条件）
- "范围外"从代码中明确不处理的情况推断（例如 `if (status == Processing) return false` → "不处理 Processing 状态下的修改"）
- 用户故事从 controller/gRPC handler 的调用场景反向推导
- 每个 feature 只对应一个代码入口：如果发现需要跨越多个不相关的 Domain Service 才能描述该 feature，说明拆得太粗，应进一步拆分

---

### modules/{Domain}/{Feature}/02-SPEC.md

```markdown
# 功能名称 — 详细需求规格 (SPEC)

> 注意：本文件只描述一个核心用户故事的需求。如果发现自己在描述多个独立用户旅程，请先拆分为多个 feature。

## 功能概述和用户故事（1 条核心故事 + 补充约束）

## 功能要求清单（编号 FR-01 起，可勾选，每条独立可测试）

## 详细的验收标准（编号 AC-FR-01 起，Given-When-Then 格式）

## 非功能需求（性能/安全/可靠性/可观测性/幂等性）

## 测试策略（覆盖率目标、必须测试的错误路径、测试环境要求）
```

**数据来源**：
- FR 清单从 Domain Service 的所有 public 方法提取（每个方法对应一条 FR）
- AC 从单元测试的 Given-When-Then 结构反向提取
- NFR 从代码中的超时设置、重试逻辑、日志语句、事务边界推断
- 错误路径从 `try-catch` 块和 `if (xxx) return false/error` 中提取
- 如果某个方法没有对应的单元测试，AC 标注 `[当前无测试覆盖]`

---

### modules/{Domain}/{Feature}/03-DESIGN.md

```markdown
# 功能名称 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构（树形列出关键文件）

## 关键接口签名和数据结构定义（用代码块，不是全文引用）

## 依赖的数据库表/字段/索引（引用 database/ 下的文档链接）

## 数据流/调用链（ASCII 图）

## 关键设计决策和取舍理由
```

**数据来源**：
- 文件结构用 `find` 或手动列出该项目下与功能相关的所有 .cs/.proto 文件
- 接口签名直接从 `Domain/Services/` 和 proto 文件中复制方法签名
- 数据库依赖从 Domain Service 中使用的 Repository 接口推断
- 调用链从 gRPC handler → Domain Service → Repository 的追踪中得出
- 设计决策从代码注释、commit message 和实现中推断（如用 JSONB 而非关系表、用 SQLite 而非 PostgreSQL 等）

---

### modules/{Domain}/{Feature}/04-TASKS.md

```markdown
# 功能名称 — 任务清单 (TASKS)

> 说明：标注任务状态（已实现/待评审/待修复/待实现）

用 JSON 数组列出任务，每个任务格式：
{
  "id": "TASK-01",
  "status": "implemented | to_review | to_fix | todo",
  "depends_on": [],
  "action": "具体要做什么",
  "files": ["相关文件路径"],
  "acceptance": "如何验证完成"
}
```

**数据来源**：
- "已实现"任务：从已有代码中提取，标注为代码评审任务
- "待修复"任务：从代码中的 TODO/FIXME 注释、已知 bug、不完整的错误处理中提取
- "待实现"任务：从 proto 中定义但未在 Service 中实现的 RPC、或文档中描述但代码中缺失的功能
- 如果没有待做任务，写上 `> 本功能已实现完成，无待办任务。以下为代码评审清单。`

---

### modules/{Domain}/{Feature}/05-TESTS.md

```markdown
# 功能名称 — 测试计划 (TESTS)

测试工具：xUnit + Moq。
现有测试文件：test/...
测试基类：TestBase（如存在）

## 单元测试 — Given-When-Then 格式

### UT-01 测试名称

- **Given**：前置条件
- **When**：触发操作
- **Then**：预期结果
```

**数据来源**：
- 从 `test/` 目录下的测试类和方法名中提取已有测试
- 每条测试的 Given-When-Then 从测试方法的 Arrange/Act/Assert 代码中反向提取
- 如果测试文件不存在，标注"当前无测试文件"
- 覆盖率目标：如果代码中没有 coverlet 配置，标注"未配置覆盖率目标"
- 在已有测试清单后，补充"遗漏的测试场景"节，列出代码中有但测试未覆盖的错误路径

---

### modules/{Domain}/{Feature}/06-CONVENTIONS.md

```markdown
# 功能名称 — 约定与规范 (CONVENTIONS)

## 命名约定
## 日志和安全要求
## 错误消息格式约定（表格：场景 → 消息文本）
```

**数据来源**：
- 命名约定从已有代码的命名模式归纳（不要凭空制定，而是观察现有代码怎么做）
- 日志规范从 `ILogger` 调用的实际日志级别和消息格式中提取
- 错误消息从代码中 `return new ...Result { ErrorMessage = "..." }` 或 `throw new ...Exception("...")` 中收集
- 如果代码中缺乏一致的模式，标注 `[当前代码中未形成统一规范，建议制定]`

---

### database/README.md

- 表清单表格，每行链接到 `tables/` 下的详细文档
- 实体关系概述
- 迁移历史链接
- "已移除的表"清单（表名、时间、原因）
- 明确声明"本目录是唯一事实源"

**数据来源**：
- 表清单从 Entity 类的 `[Table("xxx")]` 属性、DbContext 的 `DbSet<>` 属性中提取
- 实体关系从 Entity 类的导航属性和外键特性推断
- 已移除的表从 git log 中的 migration 删除操作推断
- 如果数据库使用的是 Code-First 迁移，migration 文件目录即为迁移历史来源

---

### database/tables/{table_name}.md

- 字段清单表格：字段名、类型、约束、默认值、说明
- 索引清单
- 唯一约束
- 外键关系
- 特殊说明（JSON 列格式、并发控制字段等）

**数据来源**：
- 字段清单从 Entity 类的 `[Column("xxx")]`、`[Required]`、`[MaxLength]` 等属性中提取
- 索引从 DbContext 的 `HasIndex()` 配置中提取
- 外键从 `HasOne().WithMany().HasForeignKey()` 中提取
- 字段类型映射：C# `string` → `VARCHAR(n)`，`Guid` → `UUID`，`int` → `INT`，`DateTimeOffset` → `TIMESTAMP WITH TIME ZONE`，`bool` → `BOOLEAN`

---

## 写作原则

1. **唯一事实源**：每类信息只有一个权威位置。数据库结构在 `database/`，模块文档只引用不重复。
2. **链接互联**：文档之间用相对链接互相引用，形成可导航的知识网络。
3. **逐级下钻**：顶层总览 → 功能域索引 → 功能点详情，读者可按深度逐级阅读。
4. **代码引用用路径**：引用代码文件用 `src/Domain/Services/ImageUploadDomainService.cs` 这样的项目相对路径，不用行号（行号会过时）。
5. **验收标准可验证**：每条 AC 描述具体的验证方法，让 AI 或人能直接据此编写测试。
6. **明确范围外**：每个功能文档列出"不做什么"，防止范围蔓延。
7. **ASCII 图优先**：流程图、架构图用 ASCII art，不用图片（图片不可搜索、不可 diff）。
8. **EN 标题带中文名**：`# 功能名称 (EnglishName)` 便于搜索。
9. **无代码不写文档**：如果代码库中没有某功能的实现，不要凭空编写文档。标注 `[待实现]` 或跳过该功能。
10. **标注置信度**：对于从代码推断出的内容（如用户故事、设计决策），如果代码本身没有明确表达，标注 `[推断]`。
11. **一个 feature 一个核心用户故事**：每个功能点（Feature）应该只围绕一个核心用户故事展开。拆解粒度的判断标准：
    - **正反操作是同一个功能**：例如"关联/解除关联"、"设置/清空"——它们是同一功能的正反两面，应合并为一个 feature。
    - **不同角色或不同触发路径是不同功能**：例如"学生上传"和"管理员退回"是不同用户旅程，应拆为独立 feature。
    - **一个 feature 对应一个明确的代码入口**：理想情况下每个 feature 对应一个 Domain Service 或一个 gRPC RPC 方法组。如果 03-DESIGN.md 中列出的代码文件跨越了多个不相关的 Domain Service，说明该 feature 太粗，需要拆分。
    - **故事数量自检**：如果 01-FEATURE.md 的"核心用户故事"超过了 1 条，检查是否应该拆分为多个 feature。第 2 条如果是边界条件/系统约束（如"幂等保证"、"异常不影响其他记录"），保留在同一个 feature 中作为补充说明；如果是独立的用户旅程，则拆出去。

## 执行步骤

### 第一步：代码扫描

1. 列出目标项目的完整目录结构（`find . -name "*.cs" -o -name "*.proto" | head -100`）
2. 识别项目分层：读取 `.sln` 文件和 `.csproj` 文件，理解项目间的依赖关系
3. 识别数据库实体：列出所有 Entity 类，提取表名和字段
4. 识别 gRPC/HTTP 接口：列出所有 proto 文件和 Controller 类
5. 识别领域服务：列出所有 Domain Service 类
6. 识别外部依赖：从 `Program.cs` 中找出所有 `AddGrpcClient` 或 HTTP client 注册
7. 找出已有的测试文件：`find . -path "*/test/*" -name "*.cs"`

### 第二步：功能分解

1. 按"业务域"（如 StudentProfile、ImageUpload）对代码进行第一层分组
2. 在每个域内按"功能点"进行第二层分组
3. **功能点划分标准**：
   - **一个 feature 一个核心用户故事**。正反操作（link/unlink、set/clear）合并为一个 feature；不同角色或不同触发路径拆为独立 feature。
   - 每个 feature 对应一个明确的代码入口（一个 Domain Service、一个 gRPC RPC 方法组、或一个 Worker）。
   - 如果代码文件跨越了多个不相关的 Domain Service，说明该 feature 太粗，需要拆分。
   - **自检**：看 01-FEATURE.md 的"核心用户故事"是否超过 1 条——如果是，检查第 2 条是系统约束（保留）还是独立用户旅程（拆分）。

### 第三步：生成顶层文档

按顺序生成：
1. `database/tables/*.md` — 表结构文档（基础数据）
2. `database/README.md` — 表清单索引
3. `database/relations.md` — 实体关系
4. `SystemContext.md` — 服务定位
5. `Integration.md` — 集成矩阵
6. `DataOwnership.md` — 数据主责
7. `KeyFlows.md` — 关键流程

### 第四步：生成功能点文档

对每个功能点，按 01 → 06 顺序生成 6 件套：
1. `01-FEATURE.md` — 从 gRPC handler 和 Domain Service 提取功能范围
2. `02-SPEC.md` — 从方法签名和测试代码反向提取需求和 AC
3. `03-DESIGN.md` — 从实际文件结构和接口签名生成设计文档
4. `04-TASKS.md` — 从代码 TODO/FIXME 和未实现的功能中提取任务
5. `05-TESTS.md` — 从已有的测试代码反向生成 Given-When-Then
6. `06-CONVENTIONS.md` — 从代码中归纳实际遵循的规范

### 第五步：生成索引

1. `modules/README.md` — 功能域索引
2. `Integration/README.md` — 集成点索引（Integration 目录下的文档参考 modules/ 的 6 件套结构）
3. `docs/README.md` — 总文档地图

### 第六步：验证

1. 检查所有相对链接是否有效
2. 检查所有代码路径引用是否指向实际存在的文件
3. 确认没有编造不在代码中的功能
4. 确认 `[待确认]`、`[待补充]`、`[推断]` 标注是否准确
```

---

## 使用方式

### 从零生成文档

将此提示词完整复制给 AI，并将 `<目标项目路径>` 替换为实际路径：

```
请按照 docs/templates/doc-generation-prompt.md 中的规范，
为目标项目 /path/to/project 生成 Agent 友好文档。
```

### 拆解已有文档（多 Story Feature 拆分）

如果已有文档存在"一个 feature 包含多个用户故事"的问题，使用以下提示词让 AI 进行拆解：

```
你是一个技术文档工程师。请对目标项目的 docs 目录进行 feature 拆分优化。

## 拆解目标

将"一个 feature 包含多个用户故事"的文档拆分为"一个 feature 一个核心用户故事"。

## 拆解原则

1. **只读代码验证，不编造**：拆分前先读对应代码，确认每个 story 确实对应独立的代码入口（独立的 RPC、独立的 Domain Service 方法组、或独立的 Worker）。如果代码中没有独立对应，说明两个 story 是同一功能的正反操作，不拆。
2. **拆分标准**：
   - 不同角色 → 拆（如"学生上传"和"管理员退回"是两个 feature）
   - 不同触发路径 → 拆（如"自动分析"和"手动调试分析"是两个 feature）
   - 正反操作 → 不拆（如"绑定"和"解绑"是同一个 feature）
   - 边界条件是补充说明 → 不拆（如"最后一张图片删记录"是"移除图片"的边界条件，不是独立 story）
3. **正反操作判断**：共享同一个 Domain Service 且逻辑互为逆向的（link vs unlink、set vs clear、add vs remove），放在同一个 feature 中。它们不是两个 story，而是一个功能的两种操作。
4. **命名规范**：拆出的新 feature 目录名使用动词短语（如 `LinkUserToStudent`、`ManualAnalyze`），与已存在的 feature 目录命名风格一致。如果原来的 feature 名是总称（如 `StudentCreate`），拆出的子 feature 保持该命名风格。
5. **更新索引**：拆分完成后更新 `modules/README.md` 或 `Integration/README.md` 的索引表格。

## 执行步骤

### 第一步：识别需要拆分的 feature

遍历所有 `01-FEATURE.md`，找出包含 >1 条"核心用户故事"的文档。忽略标题中包含"补充约束""边界条件""系统约束"等字样的条目（那些不算独立故事）。

### 第二步：逐个验证是否该拆

对每个候选 feature：
1. 读对应的代码文件（从 03-DESIGN.md 中获取文件路径）
2. 确认每个 story 是否对应独立的代码入口
3. 判断：独立代码入口 → 拆；共享代码入口 → 不拆

### 第三步：执行拆分

对确认需要拆分的 feature：
1. 创建新的 feature 目录（`{Domain}/{NewFeature}/`）
2. 为每个拆出的 story 生成完整的 6 件套（01-06）
3. 重写原 feature 目录的 6 件套，只保留第一个 story 的内容
4. 如果原 feature 拆完后只剩 1 个 story，考虑重命名目录名使其更精确

### 第四步：清理和索引

1. 更新 `modules/README.md` 或 `Integration/README.md`
2. 更新 `docs/README.md` 文档地图
3. 检查所有相对链接仍然有效
4. 验证每个新 feature 的 03-DESIGN.md 中代码路径引用正确

## 拆解示例

### 该拆的

**原** `AdminPortalStudentManagement` 包含 3 个故事：
- 管理学生档案（CRUD）
- 管理账户绑定（link/unlink）
- 配置开放学科

拆为 3 个 feature：
- `StudentCrud`（对应 StudentsController）
- `AccountBinding`（对应 IdentityAccountsController）
- `OpenSubjectConfig`（对应 StudentsController 的 open-subjects 相关方法）

### 不该拆的

**原** `OpenSubjectSet` 包含 2 个故事：
- 管理员为学生授权科目
- 管理员清空学生科目

不拆。理由是"清空"就是"设置空列表"的特化，共享同一个 `SetStudentOpenSubjects` RPC，是同一功能的正反操作。
```
