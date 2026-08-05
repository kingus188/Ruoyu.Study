# Pending Decisions

本文件是仓库唯一的未决设计入口，只记录当前代码仍能证实、且需要用户或架构取舍的问题。

- 决定形成后，迁入对应 ADR、能力文档或实施 Issue，并从本文件移除。
- 未决事项只阻塞各节声明的范围，不阻塞无关修复、测试或功能开发。
- 不在此记录执行日志、已完成事项、普通代码卫生建议或测试结果。

## PD-001 Portal SSO 与会话令牌安全模型

- **状态**：待决定
- **影响范围**：Identity、User/Teacher/Assistant Portal 的登录、SSO、刷新和退出
- **当前证据**：共享 SSO 控制器把 token 写入内联脚本和 `localStorage`；Teacher Portal 保存 refresh token，但 access token 过期时只清理会话，没有自动刷新。
- **A（推荐）**：改为一次性授权码交换，refresh token 仅存 HttpOnly、Secure、SameSite Cookie；Portal 后端承担刷新和退出。
- **B**：继续使用浏览器 bearer token，但采用安全 JSON 注入、严格 CSP、短期 access token 和 refresh token 轮换。
- **C**：接受当前 localStorage 与重新登录模型。
- **阻塞范围**：只阻塞 Portal 会话模型、SSO 返回契约和自动刷新实现。

## PD-002 图片资源授权与学生归属边界

- **状态**：待决定
- **影响范围**：Learner、User/Teacher/Assistant Portal 图片上传、预览和追加
- **当前证据**：共享图片端点受 Portal fallback authorization 保护，但端点接受请求提供的 `studentId` 或对象路径，没有统一区分“学生本人”与“Staff 代办”的资源归属规则。
- **A（推荐）**：学生端从认证上下文解析允许的 Student；Staff 端通过 Teaching Staff 授权显式代办，并在服务端校验资源归属。
- **B**：使用带 actor、student、路径和过期时间的签名资源能力。
- **C**：保持当前“已认证即可按请求参数操作”的边界。
- **阻塞范围**：只阻塞图片 API 的授权契约和跨学生操作。

## PD-003 服务凭据存储与轮换方式

- **状态**：待决定
- **影响范围**：Portal、Identity、OSS 及部署配置
- **当前证据**：Teacher Portal 的仓库配置仍包含非空 AppSecret；部分配置保留 mock OSS 凭据。
- **A（推荐）**：仓库只保留空值或非敏感示例，运行时通过环境变量或 Docker secrets 注入，并建立轮换步骤。
- **B**：统一接入外部 secret manager。
- **C**：继续在环境专用配置文件中保存凭据。
- **阻塞范围**：只阻塞凭据清理、轮换和部署注入方式；不阻塞不涉及密钥的功能。

## PD-004 Identity gateway 服务间认证协议

- **状态**：待决定
- **影响范围**：Teaching Staff、Admin Portal 与 Identity gateway
- **当前证据**：Teacher Portal 调用 Identity gateway 时仍通过请求头发送 AppId/AppSecret；传输安全依赖网络和 TLS。
- **A（推荐）**：使用带时间戳、nonce 和请求摘要的 HMAC 签名，并在 Identity 防重放。
- **B**：使用 mTLS 服务身份。
- **C**：保留静态 header，仅要求受控网络和 TLS。
- **阻塞范围**：只阻塞 Identity gateway 客户端认证协议变更。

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

## PD-008 错题退回的跨资源一致性

- **状态**：待决定
- **影响范围**：Mistake Learning、Learner、OSS
- **当前证据**：退回流程依次复制/删除 OSS 对象、删除 Mistake Item、创建 Returned Upload Record；后续步骤失败时没有完整补偿。
- **A（推荐）**：定义 Saga 状态和补偿动作，失败可重试并可观测。
- **B**：以 Outbox 驱动异步迁移和 Returned Record 创建，提供最终一致性。
- **C**：接受当前 best-effort 流程和人工补偿。
- **阻塞范围**：只阻塞错题退回流程的一致性重构。

## PD-009 OSS 审计任务的可靠调度与互斥

- **状态**：待决定
- **影响范围**：Storage Audit
- **当前证据**：手动触发使用 fire-and-forget `Task.Run`；运行中检查和 Run 记录创建不是单一原子互斥操作，进程退出时任务可能丢失。
- **A（推荐）**：使用有界 Channel 向现有 BackgroundService 排队，并用数据库唯一运行约束保证互斥。
- **B**：使用持久化作业表或专用任务框架，支持重试和恢复。
- **C**：保留当前进程内触发方式。
- **阻塞范围**：只阻塞手动 OSS 审计触发和任务恢复模型。

## PD-010 OSS 审计全量扫描的扩展策略

- **状态**：待决定
- **影响范围**：Storage Audit、Learner、Mistake Learning、OSS
- **当前证据**：审计任务分页读取全部上传记录和错题，在内存聚合全部路径，并对 OSS 对象逐条执行存在性查询。
- **A（推荐）**：数据主责服务提供游标式引用路径流，Storage Audit 使用分块集合运算和批量 upsert。
- **B**：保留现有 API，但增加分页并发、超时、缓存和批量数据库查询。
- **C**：接受当前全量内存聚合。
- **阻塞范围**：只阻塞大数据量 OSS 审计的扩展性改造。

## PD-011 Admin Portal 未配置 CORS 时的默认策略

- **状态**：待决定
- **影响范围**：Admin Portal Web API 部署
- **当前证据**：`AdminWeb:AllowedOrigins` 为空时应用调用 `AllowAnyOrigin`。
- **A（推荐）**：非 Development 环境启动失败；Development 只允许显式 localhost 来源。
- **B**：未配置时完全不启用跨域策略。
- **C**：保留 AllowAnyOrigin 默认值。
- **阻塞范围**：只阻塞 Admin Portal CORS 默认行为和部署配置。

## PD-012 上传记录分配的幂等与并发策略

- **状态**：待决定
- **影响范围**：Admin Portal、Learner、Mistake Learning
- **当前证据**：分配端点按请求循环创建 Mistake Item，没有请求幂等键或能够约束同一图片重复分配的数据库不变量。
- **A（推荐）**：以来源上传记录、图片路径和分配类型建立唯一业务键，并支持幂等请求键。
- **B**：使用带版本号的 Upload Record 乐观并发，在冲突时拒绝整次分配。
- **C**：保留当前行为，由 UI 防重复点击。
- **阻塞范围**：只阻塞上传记录分配契约和并发修复。

## PD-013 Admin Portal 前端测试基线

- **状态**：待决定
- **影响范围**：Admin Portal 前端
- **当前证据**：当前 `package.json` 只有 dev/build/preview，没有单元、组件或 E2E 测试框架。
- **A（推荐）**：引入 Vitest 与 Vue Test Utils，先覆盖认证、路由守卫和关键表单；跨服务流程继续由现有集成测试承担。
- **B**：只增加 Playwright E2E，以真实页面覆盖核心管理流程。
- **C**：暂不建立前端自动测试基线。
- **阻塞范围**：只阻塞 Admin Portal 前端测试框架与首批测试。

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

## PD-016 Vocabulary 词典补全数据的选型与再分发许可

- **状态**：待决定
- **影响范围**：Vocabulary 第二层词典补全数据，以及该数据作为 release 附件分发时的再分发义务
- **当前证据**：ADR-002 已确定数据来源策略——第一层示例词书自建、第二层采用外部开源词典并作为独立附件分发，但具体采用哪个词典尚未选定。该词典的字段构成决定词典表的列，其体积决定 ADR-002 中"打进镜像换取完全离线"的备选是否重新成立；其再分发许可需要用户核实。
- **A**：选定单一外部词典作为唯一补全来源，词典表按其字段建模。
- **B**：定义与来源无关的词典表结构，外部词典经转换脚本导入，允许后续更换或并存多个来源。
- **阻塞范围**：只阻塞 ADR-002 第二层（词典数据的形态与分发）。第二层可延后至公开仓库独立之后再选型，本项当前不阻塞任何进行中的工作，包括第一层示例词书、ADR-003 的 SQLite 改造、现有服务功能、认证和部署。
