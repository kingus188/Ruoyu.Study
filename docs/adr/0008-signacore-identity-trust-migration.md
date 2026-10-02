# ADR 0008: SignaCore 身份信任迁移

- 状态：Accepted（迁移窗口已于 2026-08-17 关闭，见「回滚」；第 6 条于 2026-09-30 按 IKJ8PJ/IKJ8MO 作出 ADMIN 限定范围修订；第 7 条与第 2 条于 2026-09-30 按 IKJEIC 作出 Mistake 限定范围修订，见文末）
- 日期：2026-08-14（2026-08-15 按可编辑 bootstrap 契约修订；2026-08-17 记录迁移窗口关闭；2026-09-30 记录 ADMIN 受众修订；2026-09-30 记录 Mistake 入站认证修订）

## 背景

Ruoyu 的四个 Portal、QuestionBank 与 DocLibrary 都验证 Identity JWT，但原实现分别硬编码旧 Issuer、Audience 和 HTTP metadata 行为。Identity 实现已切换为 SignaCore，Authority 可以先切换到新 HTTPS 入口，而签发 Issuer 需要独立、可回滚地迁移。

## 决策

1. 保留 `IdentityService` 作为领域能力配置节，不把业务类型和 DTO 机械重命名为产品名。
2. 六个 JWT 消费者统一使用 `Ruoyu.Study.Common.Authentication` 的 Options、启动校验和 TokenValidationParameters 工厂。
3. Authority、Issuer、Audience 独立配置；迁移期通过 `AdditionalValidIssuers` 同时接受新旧 Issuer。
4. Authority 与规范 Issuer 必须是绝对 HTTP(S) URL。HTTPS 与 `RequireHttpsMetadata=true` 是默认；只有 SignaCore 通过数据库设置显式允许 HTTP、且消费者显式设置 `RequireHttpsMetadata=false` 时才接受 HTTP。不得依据环境名、IP 范围、DNS 后缀或容器名推断部署区域。
5. Portal/QuestionBank 保持 inbound claim 映射；DocLibrary 保持 raw claim 映射。Admin/DocLibrary Cookie 仅为无 Authorization Header 请求兜底。
6. App 凭据留在部署 secret 中。SignaCore App 校验覆盖 User、Teacher、Assistant、Admin 与直接调用 token 端点的 DocLibrary；五者使用独立应用且 AudienceMode 保持 Shared，短信策略逐 App 显式选择。
7. Homework、Student、Mistake 与 doc-converter 不新增 SignaCore 运行时耦合。
8. SignaCore bootstrap 文件只包含数据库目标与内联 `MasterKey`，由 SignaCore 自己创建和编辑。Ruoyu 部署只提供可写、持久化的 `/app/config` 挂载，不再注入数据库、主密钥、JWT、SMS、回调或 Consul 配置环境变量。
9. Ruoyu 编排以 `/health/live` 判断进程可配置，以 `/health/ready` 判断可接收身份流量。live-but-not-ready 时保留 SignaCore 并停止下游启动；不得把 bootstrap/setup 状态视为 ready。

## 后果

- 缺少完整信任配置，或 HTTP Authority 未显式关闭 HTTPS metadata 时启动失败。
- Consul 信任配置变更后必须重启消费者。
- SignaCore 的全局应用设置以其业务数据库为权威；Ruoyu Consul 只保存消费方自己的 Authority/Issuer/Audience 信任快照。
- 旧 Issuer 仅在观察窗口存在；收尾时清空附加列表。
- QuestionBank 独立 SPA 的用户登录边界仍需单独设计，当前至少通过 Bearer API 合同测试验证后端。

## 回滚

原计划：观察期内保留旧 Identity 容器、数据库和密钥；回切入口前先确保旧 Issuer 仍在 `AdditionalValidIssuers`，恢复 Consul Authority 后滚动重启消费者。

**该回切路径已于 2026-08-17 随观察期结束而失效**：附加 Issuer 列表已从部署侧信任快照清空，旧 Identity 的容器、镜像、数据库快照与主密钥均已销毁，无法再回切到旧实现。此后 SignaCore 只做自身的版本回滚，不涉及信任配置变更。

`AdditionalValidIssuers` 机制本身保留在 `IdentityAuthenticationOptions` 中，供后续 Issuer 迁移复用；集成测试的 `legacy` 令牌画像继续覆盖该路径，因此测试环境的信任快照仍显式携带一个旧 Issuer。

## 2026-09-30 修订：ADMIN 应用的独立受众（IKJ8PJ / IKJ8MO）

第 6 条「五者使用独立应用且 AudienceMode 保持 Shared」限定范围修订：仅 **ADMIN** 应用规划改用独立受众（Hosted Login 授权码流程的 access-token `aud` 为应用 AppId），其余 USER/TEACHER/ASSISTANT/DOCLIBRARY 的 Shared 受众不变。落地顺序：

1. 先让消费方建立受控兼容窗口：Teacher Portal 与 Assistant Portal 的管理控制器（Ruoyu.Admin 代理消费的 `api/admin/*`）通过 `IdentityService:AdminAudience`（取 `IDENTITY_APP_ID_ADMIN`）额外接受 `aud=Admin AppId` 且 `role=admin` 的令牌，范围严格限于这些管理端，不放宽普通 `[Authorize]` 端点（IKJ8PJ，已实现）。
2. 之后才由 `register-apps.sh` 将 `ADMIN` 切换为 `PerApplication` 并注册精确 Redirect/PostLogout URI 与 OIDC policy，执行跨服务 E2E，并在旧共享 admin 令牌过期后收紧移除兼容窗口（IKJ8MO 及后续切片，依赖真实部署顺序）。脚本落点（IKJCMI，已实现）：`register-apps.sh` 以 `ADMIN_AUDIENCE_MODE=PerApplication`（配 `ADMIN_REDIRECT_URIS`、可选 `ADMIN_POST_LOGOUT_URIS`）表达切换运行，按「注册缺失 URI → 翻转受众 → 启用 Confidential 授权码策略 → 删除多余注册」固定顺序幂等收敛，`ADMIN_AUDIENCE_MODE=Shared` 为显式回滚；两个 Portal 的 `start-api.sh` 接受可选 `IDENTITY_ADMIN_APP_ID` 并映射为 `IdentityService__AdminAudience`（第 1 步窗口的部署接线，`rebuild-and-test.sh` 自动传递）。收紧开关落点（IKJE0J，已实现）：`IdentityService:AdminApiStrictAudience`（默认 `false`）为 `true` 时 `RuoyuAdminApi` 策略只注册 `RuoyuAdminAudience` scheme，管理端只接受 Admin AppId 受众且 `role=admin` 的令牌，`true` 且 `AdminAudience` 未配置时启动显式失败；`start-api.sh` 接受可选 `IDENTITY_ADMIN_API_STRICT` 映射为该开关（`rebuild-and-test.sh` 按条件透传，默认不传），实际启用时点与回滚演练仍由父项在 E2E 通过且旧共享令牌过期后执行。

签发侧（SignaCore 应用设置）不因第 1 步改变；本修订只约束本仓库消费方的接受行为。

## 2026-09-30 修订：Mistake 入站 JWT 认证（IKJEIC）

第 7 条「Homework、Student、Mistake 与 doc-converter 不新增 SignaCore 运行时耦合」限定范围修订：仅 **Mistake** 允许一项 SignaCore 运行时耦合——经共享信任快照（`IdentityService` 配置节 + `Ruoyu.Study.Common.Authentication`）对全部 18 个 `/api/*` 业务端点做 JWT Bearer 验证；Homework、Student 不变，doc-converter 已随 ADR-0009 废弃。同步第 2 条的消费者表述：Mistake 成为使用共享认证组件（Options、启动校验、TokenValidationParameters 工厂）的第七个 JWT 消费者。落地语义：

1. 默认保持匿名兼容窗口：`IdentityService:MistakeApiStrictAuth`（共享 `IdentityAuthenticationOptions` 的启动快照，默认 `false`）为 `false` 时 `/api/*` 不加认证要求，无效令牌视为匿名，未配置 `IdentityService` 也能启动且不访问 JWKS；有效令牌（共享受众或 Admin AppId 受众）仍解析进 `HttpContext.User`，供父项 [#IKIZY0](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKIZY0) 切片②的逐资源授权使用。
2. 收紧窗口：`MistakeApiStrictAuth=true` 时 `/api/*` 要求已认证（共享受众与 Admin AppId 受众任一 scheme，`IdentityService:AdminAudience` 未配置时该受众失败关闭），验证失败一律 401；根端点与后续健康端点保持匿名；信任配置（Authority/Issuer/Audience）缺失或不完整时启动显式失败，错误只引用配置键。开关为启动快照，回滚 = 置 `false` 重启。
3. 调用方令牌透传：共享 `MistakeBff.HttpClients` 的 `AddMistakeHttpClient` 在 Portal 当前请求携带 Authorization Bearer 时向 Mistake 透传同一 Bearer，不缓存、不改写、不落盘；三个 Portal 无需代码改动。
4. 本切片只建立「调用方可信身份」，不做逐资源归属/角色授权（父项切片②），也不决定强制启用时点（父项在消费者升级与联测后决定）。

## 2026-10-02 修订：隔离真实 provider 的验证边界（IKJI9B）

55.10已有共享HTTP issuer及外部消费产品，因此真实HTTPS签发验收先使用独立Production SignaCore/PG15合成库，固定已审计版本/digest，官方bootstrap/setup生成rootkey，ADMIN固定ID通过官方pre-seed注册Confidential/PerApplication及精确HTTPS URI。专有CA仅caller显式信任；TLS代理只信任精确自有源IP。部署与真实Code/S256/JWKS验签入口见 [隔离provider能力](../deploy-test/IsolatedOidcProvider.md)。

该证据只覆盖provider真实安装、签发、负向与恢复，不宣称共享issuer迁移、Portal/Admin会话/资源授权、Ruoyu.Admin #41 UI或strict启用完成。probe接收器只作协议端点；下一步仍须部署固定消费者版本、以该Authority和受限secret路径显式配置信任，逐资源/角色联验与回退通过后才决定strict启用。停止/回退只处置本owner资源，保留合成库、rootkey与secret，不回滚共享配置或真实业务数据。
