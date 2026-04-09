# QuantumZhou.Identity 代码审计报告

## 1. 审计概述
本次审计基于最新提交的代码实现，排除了已修复的历史问题（RSA 持久化、哈希升级、定时清理、回调解耦骨架），专注于当前代码库中**仍存在的缺陷**与**处于 Mock（伪造）状态的功能**。

## 2. 当前存在的缺陷与隐患

#### 🔴 缺陷 1：动态回调注入缺乏“优雅降级”与异常处理
- **代码现状**：在 `AuthServiceImpl.cs` 中，直接使用了 `await _callbackService.FetchExternalClaimsAsync(...)` 获取外部权限，没有使用 `try-catch` 包裹。
- **危害**：如果业务系统的回调接口宕机、超时或返回 500 错误，将抛出异常导致整个 Identity 的 `GetToken` 流程崩溃。这违反了架构文档中“回调超时/失败时实施优雅降级”的设计原则。
- **修复建议**：增加 `try-catch` 捕获 HTTP 异常或超时异常。在发生异常时记录错误日志，并跳过外部权限注入，仅使用本地基础权限完成 JWT 签发。

#### 🟡 缺陷 2：全系统缺乏结构化日志记录 (Logging)
- **代码现状**：核心服务类（如 `AuthServiceImpl` 和各个 `Validator`）中没有注入 `ILogger<T>`。
- **危害**：作为核心鉴权系统，一旦发生签名失败、回调超时、网关 AppId 鉴权失败等安全事件，没有任何日志可以用于追溯和排查问题，这在微服务排错中是致命的。
- **修复建议**：为所有核心类注入 `ILogger`，并在关键路径（如登录失败、回调异常、刷新令牌吊销等）记录详细的警告和错误日志。

#### 🔴 缺陷 3：DI 容器作用域捕获异常 (Captive Dependency)
- **代码现状**：在 `Program.cs` 中，`IKeyManager` 被注册为单例（`AddSingleton`），但在其实现类 `KeyManager` 中却通过构造函数直接注入了 `IdentityDbContext`（默认是 `Scoped` 作用域）。
- **危害**：这是一个经典的 .NET 依赖注入反模式。单例服务持有 Scoped 服务会导致 DbContext 变成伪单例，这完全破坏了 EF Core 的非线程安全设计。在并发请求下，必然会抛出 `InvalidOperationException` (DbContext 并发使用) 或 `ObjectDisposedException`，直接导致身份服务在生产环境崩溃。
- **修复建议**：
  1. 将 `IKeyManager` 的注册生命周期改为 `Scoped`（推荐，因为签发 Token 本身也是 Scoped 操作）。
  2. 或者在 `KeyManager` 内部注入 `IServiceScopeFactory`，在需要查询数据库时动态创建 Scope 来获取 DbContext。

#### 🔴 缺陷 4：AppSecret 时序攻击漏洞 (Timing Attack)
- **代码现状**：在 `AuthServiceImpl.cs` 的 `ValidateGatewayAsync` 方法中，验证网关密钥的代码为 `if (app.AppSecret != appSecret)`。
- **危害**：普通的字符串 `!=` 比较是逐字节进行的，一旦遇到不匹配的字符就会立即返回。攻击者可以通过测量 HTTP 请求的响应时间微小差异，逐字节推测出正确的 `AppSecret`，这被称为“时序攻击”。
- **修复建议**：使用 .NET 原生的 `CryptographicOperations.FixedTimeEquals` 方法进行恒定时间比较，消除响应时间差异。

#### 🟡 缺陷 5：数据库私钥明文存储风险
- **代码现状**：`KeyManager` 将生成的 RSA 私钥参数（如 D, P, Q）直接以 Base64 明文形式保存在 `SecurityKeyEntity` 数据库表中。
- **危害**：如果数据库发生拖库泄露，攻击者将直接获得最高权限的 RSA 私钥，从而可以伪造任意用户的合法 JWT 令牌，彻底接管所有下游微服务。
- **修复建议**：
  1. 应对存入数据库的私钥字段使用对称加密（如 AES-GCM）进行二次加密，加密密钥（Master Key）保存在环境变量或 Azure KeyVault 中。
  2. （长期方案）直接使用云厂商的 KMS（Key Management Service）来接管签名，私钥彻底不落本地。

---

## 3. 最新的 Todo List (修复计划)

- [ ] **修复依赖注入生命周期崩溃问题 (修复缺陷 3)**
  - [ ] 在 `Program.cs` 中，将 `IKeyManager` 的注册方式从 `AddSingleton` 改为 `AddScoped`。

- [ ] **防御 AppSecret 时序攻击 (修复缺陷 4)**
  - [ ] 在 `AuthServiceImpl.cs` 中，将 `app.AppSecret != appSecret` 替换为 `!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(app.AppSecret), Encoding.UTF8.GetBytes(appSecret))`。

- [ ] **增强 RSA 私钥数据库存储安全 (修复缺陷 5)**
  - [ ] 在 `KeyManager.cs` 存取私钥参数时，增加基于环境变量密码的 AES 对称加密/解密逻辑，拒绝明文存储私钥。

- [ ] **实现回调机制的优雅降级 (修复缺陷 1)**
  - [ ] 在 `AuthServiceImpl.cs` 中为 `FetchExternalClaimsAsync` 调用增加 `try-catch` 块。
  - [ ] 确保回调失败时记录错误，依然能成功签发仅包含基础 Claims 的 JWT。

- [ ] **引入全局审计与错误日志 (修复缺陷 2)**
  - [ ] 在 `AuthServiceImpl`、各个 `Validator` 以及 `KeyManager` 的构造函数中注入 `ILogger<T>`。
  - [ ] 记录重要的安全事件：非法 AppId 尝试、密码错误、Token 刷新等。