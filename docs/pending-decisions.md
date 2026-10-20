# Pending Decisions

本文件是仓库唯一的未决设计入口，只记录当前代码仍能证实、且需要用户或架构取舍的问题。

- 决定形成后，迁入对应 ADR、能力文档或实施 Issue，并从本文件移除。
- 未决事项只阻塞各节声明的范围，不阻塞无关修复、测试或功能开发。
- 不在此记录执行日志、已完成事项、普通代码卫生建议或测试结果。

## PD-001 Browser access-token hardening and automatic refresh

- **状态**：待决定
- **Scope**: Browser access-token storage/presentation and any future automatic refresh beyond the established login deadline in User/Teacher/Assistant Portal.
- **Evidence**: Ordinary APIs still consume browser Bearer tokens; access tokens remain exposed to same-origin script. Existing Portal expiry handling requires a new login rather than automatic refresh.
- **Choices requiring a separate decision**: Retain bounded browser Bearer access with additional CSP/storage protections, or migrate ordinary API access to a cookie-only BFF boundary. Separately decide whether longer sessions/automatic refresh are required, including their lifetime, revocation and logout contract.
- **Blocking scope**: Only those access-token hardening and automatic-refresh changes. It does not block retained-form continuous switching under [ADR-0020](./adr/0020-portal-root-session-switching.md) and its [capability contract](../src/ruoyu.common/docs/bff-shared/PortalSwitching.md), which own original-refresh authority and the one-time SSO return. This remainder does not reopen the settled continuous-switch or existing-login-form requirements.

## PD-003 服务凭据存储与轮换方式

- **状态**：待决定
- **影响范围**：Portal、Identity、OSS 及部署配置
- **当前证据**：Teacher Portal 的仓库配置仍包含非空 AppSecret；部分配置保留 mock OSS 凭据。
- **A（推荐）**：仓库只保留空值或非敏感示例，运行时通过环境变量或 Docker secrets 注入，并建立轮换步骤。
- **B**：统一接入外部 secret manager。
- **C**：继续在环境专用配置文件中保存凭据。
- **阻塞范围**：只阻塞凭据清理、轮换和部署注入方式；不阻塞不涉及密钥的功能。

Mistake→Student 独立服务签发钥匙的存储与轮换已限定为 [ADR-0014](./adr/0014-mistake-student-local-service-identity.md) 的外部 secret 文件和只读 mount；不包含本项 Portal/Identity/OSS 范围。

## PD-004 Identity gateway 服务间认证协议

- **状态**：待决定
- **影响范围**：Teaching Staff、Admin Portal 与 Identity gateway
- **当前证据**：Teacher Portal 调用 Identity gateway 时仍通过请求头发送 AppId/AppSecret；传输安全依赖网络和 TLS。
- **A（推荐）**：使用带时间戳、nonce 和请求摘要的 HMAC 签名，并在 Identity 防重放。
- **B**：使用 mTLS 服务身份。
- **C**：保留静态 header，仅要求受控网络和 TLS。
- **阻塞范围**：只阻塞 Identity gateway 客户端认证协议变更。

- **关联**：Admin Portal 已于 [ADR-0010](./adr/0010-extract-ruoyu-admin.md) 迁出为外部仓库 Ruoyu.Admin，它作为本决策的消费方之一继续以 `X-Admin-AppId` / `X-Admin-AppSecret` 调用 Identity gateway；协议变更后需同步该仓库的 `IdentityProxyMiddleware` 与 `IdentityAccountsController`。

## PD-005 短信发送的手机号维度限流

- **状态**：待决定
- **影响范围**：Identity 与各 Portal 的短信验证码发送
- **当前证据**：Identity 已有全局 IP 限流和 OTP 验证尝试锁定，但没有手机号维度的发送频率限制。
- **A（推荐）**：在 Identity 同时按 IP、手机号和应用限流，分布式部署使用共享计数器。
- **B**：只增加手机号固定窗口限制，保留现有 IP 全局限制。
- **C**：接受当前全局 IP 限流。
- **阻塞范围**：只阻塞短信发送防滥用策略。

## PD-007 Portal 聚合查询的批量契约

- **状态**：待决定
- **影响范围**：Teacher/Admin Portal、Learner、Mistake Learning
- **当前证据**：审核列表会跨分页收集上传记录并逐上传查询条目；Admin Mistake 列表会逐 Student 查询名称。
- **A（推荐）**：由数据主责服务提供满足 Portal 视图的批量查询契约，Portal 只做有限聚合。
- **B**：增加通用批量 Student 查询和 Mistake 批量详情接口，由 Portal 组装。
- **C**：保留当前逐项查询，依靠数据量较小的假设。
- **阻塞范围**：只阻塞相关列表的性能重构和新批量 API。

- **关联**：Admin Portal 已于 [ADR-0010](./adr/0010-extract-ruoyu-admin.md) 迁出为外部仓库 Ruoyu.Admin。批量契约仍由本仓库的 Student / Mistake 主责，落地后需同步 Ruoyu.Admin 的 `Ruoyu.Admin.ServiceClients`——该库是手写镜像副本，没有编译期同步。

上传记录新来源模式的幂等与并发选择（原 PD-012 A）已采用 [ADR-0016](./adr/0016-mistake-retained-source-intake.md) 和能力模型。旧重复关系审计、保留合并及外部 Admin 调用方升级是已知实施范围，追踪于 [IKIZY2](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKIZY2)，不继续作为未决设计。

## PD-014 User Portal PDF iframe 隔离策略

- **状态**：待决定
- **影响范围**：User Portal PDF 预览
- **当前证据**：`RecordDetail.vue` 直接把 PDF URL 放入无 sandbox 的 iframe，并允许新窗口打开。
- **A（推荐）**：限制预览来源，增加最小 sandbox 与 CSP，并为新窗口使用 `noopener`。
- **B**：改为受控 PDF 渲染组件，不加载第三方文档上下文。
- **C**：保留当前 iframe 预览。
- **阻塞范围**：只阻塞 PDF 预览安全策略。

## PD-015 上传哈希缓存的容量与部署模型

- **状态**：待决定
- **影响范围**：User/Teacher/Assistant Portal 图片上传
- **当前证据**：共享上传端点把 staging path 到 SHA-256 的映射写入一小时 TTL 的 `IMemoryCache`；Portal 仅调用 `AddMemoryCache()`，没有容量上限。
- **A（推荐）**：为缓存设置 SizeLimit、单项大小和清理指标；缓存缺失时继续使用现有后端回退。
- **B**：把短期映射放入 Redis，以支持多实例 Portal。
- **C**：保留当前单实例无容量上限缓存。
- **阻塞范围**：只阻塞上传哈希缓存的资源限制和多实例部署。
