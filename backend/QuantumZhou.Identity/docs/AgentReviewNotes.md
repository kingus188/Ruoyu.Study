# Agent Review Notes

## 1. 本轮任务范围

对 QuantumZhou.Identity 项目的 docs 目录进行全面整理和优化（第二轮）：
- 与代码交叉验证所有数据库表文档、总览文档和功能点文档的准确性
- 丰富 Profile、Gateway、Security、Admin 模块的薄文档（02-SPEC、03-DESIGN、05-TESTS）
- 扩展 Integration/README.md，补充外部系统接口契约和失败语义
- 为 Database.md 添加过时声明
- 修复文件路径引用错误
- 更新审阅记录

## 2. 已完成的文档调整

### 本轮新增/修改

| 操作 | 说明 |
|------|------|
| 修改 `docs/Database.md` | 添加过时声明，指向 `docs/database/README.md` 为唯一事实源 |
| 重写 `docs/Integration/README.md` | 扩展为交互矩阵 + 3 个外部系统的接口契约、失败语义、配置要求 |
| 修复 `docs/modules/Auth/GetToken/03-DESIGN.md` | CallbackUrlValidator.cs 路径从 `Domain/` 修正为 `Domain/Services/` |
| 丰富 Profile/NicknameManagement 02/03/05 | 补充非功能需求、接口签名、数据流、Given-When-Then 测试用例 |
| 丰富 Gateway/UserQuery 02/03/05 | 补充非功能需求、接口签名、数据流、Given-When-Then 测试用例 |
| 丰富 Security/KeyManagement 02/03 | 补充加密流程细节、HKDF 参数、非功能需求、设计决策 |
| 丰富 Security/DataCleanup 02/03 | 补充 Given-When-Then AC、7 步清理序列数据流、设计决策 |
| 丰富 Security/AuditLogging 02/03 | 补充 AC 细节、RecordLoginAsync/RecordActionAsync 数据流、设计决策 |
| 丰富 Admin/UserManagement 02/03/05 | 补充 AC 细节、管理员登录数据流、Cookie 安全属性、测试用例 |
| 丰富 Admin/AppManagement 02/03/05 | 补充 AC 细节、CreateApp 数据流、AppSecret 生成方式、测试用例 |

### 代码交叉验证结果（本轮）

| 验证项 | 结果 |
|--------|------|
| 10 张数据库表字段与 Entity 类 | 一致 |
| 16 个索引与 IdentityDbContext.OnModelCreating | 一致 |
| IdentityConstants 常量值（BCryptWorkFactor=12, MaxFailedLoginAttempts=5, LoginLockoutMinutes=15, CallbackTimeoutSeconds=2, KeyRotationDays=30, CleanupIntervalHours=24, LoginHistoryRetentionDays=90, AuditLogRetentionDays=365） | 一致 |
| gRPC 方法与 auth.proto | 一致 |
| Admin API 端点与 AdminController | 一致 |
| Gateway API 端点与 GatewayController | 一致 |
| Profile API 端点与 ProfileController | 一致 |
| Program.cs DI 注册与文档描述 | 一致 |
| 所有文档相对链接 | 有效 |
| 所有代码路径引用 | 有效（已修复 CallbackUrlValidator.cs 路径） |

### 最终目录结构

```
docs/
├── README.md                  # 薄入口
├── AgentReviewNotes.md        # 审阅记录
├── BusinessRequirements.md    # 保留的旧文档（业务需求参考）
├── Database.md                # 已过时（已添加过时声明）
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
│   ├── README.md              #   表清单、迁移历史
│   ├── relations.md           #   实体关系图
│   ├── migrations.md          #   迁移历史
│   └── tables/ (10 files)     #   每表一个文件
│
├── modules/                   # 内部业务能力
│   ├── README.md              #   功能域索引
│   └── {Domain}/{Feature}/ (10 × 6 件套)
│
└── Integration/               # 外部系统交互
    └── README.md              #   交互矩阵 + 接口契约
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

### REVIEW-05: Database.md 处置

- **问题描述**：`docs/Database.md` 已添加过时声明，但仍保留在根目录
- **已查阅的代码/配置/测试证据**：`docs/Database.md` 与 `docs/database/` 目录内容重复且过时
- **建议人工如何复核**：确认是否直接删除 `docs/Database.md`，或继续保留带过时声明

### REVIEW-06: appsettings.json 中 AdminBootstrap 密码硬编码

- **问题描述**：`appsettings.json` 中 `AdminBootstrap:Password` 默认值为 `Admin@2026`，明文存储在配置文件中
- **已查阅的代码/配置/测试证据**：`backend/Host/appsettings.json`
- **为什么仍无法完全确认**：可能是开发环境默认值，生产环境应通过环境变量覆盖
- **建议人工如何复核**：确认生产环境是否通过环境变量或 secrets 管理覆盖此值

### REVIEW-07: Teacher Portal 测试应用硬编码

- **问题描述**：`Program.cs` 中硬编码了 Teacher Portal 测试应用的 AppId 和 AppSecret，在每次启动时检查并创建
- **已查阅的代码/配置/测试证据**：`backend/Host/Program.cs` 中 `teacherAppId = "a6eab9bd87404c0ababc910114d11a62"` 和 `teacherAppSecret = "cGzoAwXaP+PahtD3qXYVY75IJiPWtfbt/4SIt+WrKoQ="`
- **为什么仍无法完全确认**：可能是开发/测试环境的便利代码，生产环境不应包含
- **建议人工如何复核**：确认是否应将测试应用初始化移至迁移脚本或管理 API，避免硬编码在启动代码中

## 4. 证据不足但已落盘的内容

| 内容 | 文档位置 | 标注 |
|------|----------|------|
| 回调降级不阻塞登录的设计决策 | modules/Auth/GetToken/03-DESIGN.md | [推断] |
| 密码策略要求（8 字符、大小写+数字） | database/tables/password_credentials.md | 从代码确认 |
| Teacher Portal 测试应用硬编码在 Program.cs | database/tables/app_registrations.md | 从代码确认 |
| BCrypt WorkFactor 运行时默认 11（配置覆盖常量 12） | database/tables/password_credentials.md | 从代码确认 |

## 5. 风险与后续建议

1. **测试覆盖不足**：AdminController、GatewayController、ProfileController、RegisterCallback、RevokeRefreshToken 均无单元测试覆盖，建议优先补充
2. **bypass code 安全风险**：SmsValidator 中的硬编码 bypass code "666666" 如果在生产环境生效，存在安全风险
3. **内存分页性能风险**：Admin 和 Gateway 控制器的内存分页在数据量增长后可能成为性能瓶颈
4. **配置安全**：appsettings.json 中包含明文密码默认值和测试应用密钥，生产部署时应确保通过环境变量覆盖
5. **测试应用硬编码**：Teacher Portal 测试应用的 AppId/AppSecret 硬编码在 Program.cs 中，生产环境应移除
6. **文档持续维护**：后续代码变更（新增表、新增字段、新增 API）时应同步更新 `docs/database/` 和对应模块文档
