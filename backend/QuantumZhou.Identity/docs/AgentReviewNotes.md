# Agent Review Notes

## 1. 本轮任务范围

对 QuantumZhou.Identity 项目的 docs 目录进行全面整理和优化：
- 将散落在 `docs/` 根目录的总览类正式文档收拢到 `docs/overview/`
- 与代码交叉验证所有数据库表文档、总览文档和功能点文档
- 新增 `docs/development/` 目录承载跨模块开发执行信息
- 更新所有导航和索引

## 2. 已完成的文档调整

### 目录结构重组

| 操作 | 说明 |
|------|------|
| 迁移 7 份总览文档 → `docs/overview/` | SystemContext、Integration、KeyFlows、DataOwnership、Requirements、Design、DotNetCodingPolicy |
| 新增 `docs/overview/README.md` | 总览文档索引 |
| 更新 `docs/README.md` | 改为薄入口，只负责导航 |
| 新增 `docs/development/` 目录 | 本地启动、配置参考、验证方法 |
| 新增 `docs/development/README.md` | 开发执行支持入口 |
| 新增 `docs/development/LocalSetup.md` | 本地环境搭建步骤 |
| 新增 `docs/development/Configuration.md` | 全部配置项参考（从 Program.cs 和 appsettings.json 提取） |
| 新增 `docs/development/Verification.md` | 服务启动后验证方法 |
| 删除根目录旧文件 | 已迁移的 7 个总览文件从根目录删除 |

### 代码交叉验证结果

| 验证项 | 结果 |
|--------|------|
| 10 张数据库表字段与 Entity 类 | 一致 |
| 16 个索引与 IdentityDbContext.OnModelCreating | 一致 |
| IdentityConstants 常量值 | 一致 |
| gRPC 方法与 auth.proto | 一致 |
| Admin/Gateway/Profile API 端点与 Controller | 一致 |
| Program.cs DI 注册与文档描述 | 一致 |

### 最终目录结构

```
docs/
├── README.md                  # 薄入口
├── AgentReviewNotes.md        # 审阅记录
├── BusinessRequirements.md    # 保留的旧文档
├── Database.md                # 已过时的旧文档
│
├── overview/                  # 总览类正式文档
│   ├── README.md              #   总览索引
│   ├── SystemContext.md       #   服务定位
│   ├── Integration.md         #   集成矩阵
│   ├── KeyFlows.md            #   关键流程
│   ├── DataOwnership.md       #   数据主责
│   ├── Requirements.md        #   需求摘要
│   ├── Design.md              #   架构摘要
│   └── DotNetCodingPolicy.md  #   编码规范
│
├── development/               # 开发执行支持
│   ├── README.md              #   开发执行入口
│   ├── LocalSetup.md          #   本地环境搭建
│   ├── Configuration.md       #   配置项参考
│   └── Verification.md        #   验证方法
│
├── database/                  # 数据库唯一事实源
│   ├── README.md
│   ├── relations.md
│   ├── migrations.md
│   └── tables/ (10 files)
│
├── modules/                   # 内部业务能力
│   ├── README.md
│   └── {Domain}/{Feature}/ (10 × 6 件套)
│
└── Integration/               # 外部系统交互
    └── README.md
```

## 3. 待人工审核事项

### REVIEW-01: SmsValidator 硬编码 bypass code

- **问题描述**：`SmsValidator.ValidateAsync` 中硬编码了 bypass code `"666666"`，任何使用该验证码的请求都会直接通过验证，跳过 OTP 验证
- **已查阅的代码/配置/测试证据**：
  - `backend/Domain/Validators/SmsValidator.cs`：`const string bypassCode = "666666"; var verified = request.Code == bypassCode;`
  - 未找到任何配置项控制此行为
  - 未找到测试覆盖此 bypass 逻辑
- **为什么仍无法完全确认**：无法确定这是开发调试用的临时代码还是有意为之的测试入口
- **建议人工如何复核**：确认 bypass code 的用途；如果是调试遗留，应移除或改为可配置项

### REVIEW-02: GatewayValidationService 返回空 AccountEntity

- **问题描述**：`GatewayValidationService.ValidateAsync` 成功时返回 `ValidationResult.Success(new AccountEntity { Id = Guid.Empty }, "Gateway")`
- **已查阅的代码/配置/测试证据**：
  - `backend/Domain/Services/GatewayValidationService.cs`
  - `AuthServiceImpl.ValidateGatewayAsync` 仅检查 `appValidation.IsSuccess`，不使用返回的 Account
- **为什么仍无法完全确认**：网关验证的语义是验证应用身份而非用户身份，返回空 AccountEntity 是为了复用 ValidationResult 类型
- **建议人工如何复核**：考虑是否应引入专用的 GatewayValidationResult 类型

### REVIEW-03: RegisterCallback 未验证 CallbackUrl 格式

- **问题描述**：`AuthServiceImpl.RegisterCallback` 未调用 `CallbackUrlValidator.Validate()`，而 `CallbackService.FetchExternalClaimsAsync` 在实际回调时会验证 URL
- **已查阅的代码/配置/测试证据**：
  - `backend/Service/AuthServiceImpl.cs`：RegisterCallback 方法无 URL 验证
  - `backend/Domain/CallbackService.cs`：CallbackService 在回调时验证 URL
- **为什么仍无法完全确认**：可能是设计选择（注册时不限制，使用时才验证），也可能是遗漏
- **建议人工如何复核**：确认是否应在注册时就验证 CallbackUrl 格式

### REVIEW-04: AdminController 和 GatewayController 内存分页

- **问题描述**：先 `ToListAsync()` 加载到内存，再在内存中分页
- **已查阅的代码/配置/测试证据**：
  - `backend/Host/Controllers/AdminController.cs`
  - `backend/Host/Controllers/GatewayController.cs`
  - 原因是 EF Core 不支持在 Select 中嵌套子查询后分页
- **为什么仍无法完全确认**：当前数据量可能不大，但大数据量下会有性能问题
- **建议人工如何复核**：评估当前数据量是否需要优化为数据库层面分页

### REVIEW-05: 旧文档 Database.md 过时

- **问题描述**：`docs/Database.md` 缺少新表和新字段，与 `docs/database/` 目录内容重复
- **已查阅的代码/配置/测试证据**：`docs/Database.md` 与 `backend/Database/IdentityDbContext.cs` 对比
- **建议人工如何复核**：确认是否删除旧 `docs/Database.md`，或在其中添加指向 `docs/database/README.md` 的重定向说明

### REVIEW-06: appsettings.json 中 AdminBootstrap 密码硬编码

- **问题描述**：`appsettings.json` 中 `AdminBootstrap:Password` 默认值为 `Admin@2026`，明文存储在配置文件中
- **已查阅的代码/配置/测试证据**：`backend/Host/appsettings.json` 第 71 行
- **为什么仍无法完全确认**：可能是开发环境默认值，生产环境应通过环境变量覆盖
- **建议人工如何复核**：确认生产环境是否通过环境变量或 secrets 管理覆盖此值

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 |
|------|----------|------|
| 回调降级不阻塞登录的设计决策 | modules/Auth/GetToken/03-DESIGN.md | [推断] |
| 密码策略要求（8 字符、大小写+数字） | database/tables/password_credentials.md | 从代码确认 |
| Teacher Portal 测试应用硬编码在 Program.cs | database/tables/app_registrations.md | 从代码确认 |

## 5. 风险与后续建议

1. **测试覆盖不足**：AdminController、GatewayController、ProfileController、RegisterCallback、RevokeRefreshToken 均无单元测试覆盖，建议优先补充
2. **bypass code 安全风险**：SmsValidator 中的硬编码 bypass code "666666" 如果在生产环境生效，存在安全风险
3. **内存分页性能风险**：Admin 和 Gateway 控制器的内存分页在数据量增长后可能成为性能瓶颈
4. **旧文档维护**：docs/Database.md 与新 docs/database/ 目录内容重复且过时，建议统一维护入口
5. **Integration 目录**：当前 Integration 目录下仅有一个 README.md，外部系统交互的详细文档已包含在 modules/Auth 中，可考虑简化 Integration 目录结构
6. **配置安全**：appsettings.json 中包含明文密码默认值，生产部署时应确保通过环境变量覆盖
