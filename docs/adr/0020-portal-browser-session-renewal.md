# ADR 0020: Portal 浏览器会话自动续期

- 状态：Accepted
- 日期：2026-10-23
- 取代：`docs/pending-decisions.md` 原 PD-001（选定方案 B）

## 背景

三个 Portal 前端登录后把各自的 access/refresh token 写入 `localStorage`（键见[同域连续切换契约](../../src/ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)）。关闭浏览器不会清除它们，但 `useAuth` 在页面恢复或请求前发现 access token 过期，就删除它并要求重新登录。refresh token 只在门户切换时使用，三个 Portal 没有续期端点。因此，只要隔了 access token 有效期再打开页面，用户就得重新登录。

SignaCore 旧版 `POST /api/auth/token` 的 `refresh_token` grant 已经具备续期所需的语义：

- 以 Portal 自己的 AppId/AppSecret 调用；同应用 refresh token 一次性使用，成功后轮换并返回新的一对令牌，再次使用旧值得到 `invalid_grant`。
- 业务失败（过期、撤销、已消费、账号停用）是 HTTP 200 + `success=false`。
- 默认有效期由 SignaCore 配置：access token `Jwt:TokenExpirationHours`（默认 2 小时），refresh token `RefreshToken:ExpirationDays`（默认 7 天，每次轮换重新计时）。
- 续期签发的 token 的 `auth_method` 为 `RefreshToken`。

## 决策

采用 PD-001 方案 B：继续用 `localStorage` 保存 bearer 与 refresh token，增加续期端点，前端自动续期。

**后端。** `PortalAuthBff.Shared` 提供匿名 `POST /api/auth/refresh`，三个 Portal 都通过程序集发现暴露它（教职端经代理为 `/teacher/api/auth/refresh`、`/assistant/api/auth/refresh`）。它只接收 JSON `{ refreshToken }`，用本 Portal 的应用凭据经既有 `IIdentityTokenExchange` 做 `refresh_token` 交换，成功返回新的 access/refresh token 及有效期，并禁止缓存。它不读取 Cookie，不接受跨站请求，不做账号、学生、角色或科目投影：权限仍由每个业务请求与 `/api/auth/me` 判定。SignaCore 拒绝时返回 401，SignaCore 不可用或成功结果不完整时返回 502，均不返回任何凭据。线上合同见[会话续期契约](../../src/ruoyu.common/docs/bff-shared/PortalAuthBff.md#会话续期契约)。

**前端。** 共享 `utils/sessionRefresh.ts` 统一续期：

- 时机：恢复会话时 access token 缺失、已过期或 60 秒内到期；`apiFetch` 发请求前同样检查；业务请求收到 401 时续期一次，并只重试该请求一次。
- 并发：同一标签页内同一 Portal 只有一个续期请求；浏览器支持 Web Locks 时，同源各标签页按 Portal 串行续期，拿到锁后先重读存储，别的标签页已续期就直接用新值。
- 轮换竞态：被拒绝后，如果存储里的 refresh token 已被别处替换且新 access token 有效，就沿用新值，不登出。
- 结果：401 时清除本站点凭据并要求重新登录；网络错误或 502 时保留 refresh token，本次操作失败，之后可以再试。退出、换账号或门户切换发生在续期期间时，丢弃迟到的结果。

## 后果

- 只要在 refresh token 有效期内（默认 7 天，按轮换滑动）再次打开，同一浏览器就不用重新登录。浏览器清理站点数据、无痕窗口和部分内置浏览器仍然需要登录。
- 风险基本不变：refresh token 原本就存放在 JS 可读的 `localStorage` 中，并能通过门户切换交换出新凭据。本决定没有增加 CSP，也没有缩短有效期；XSS 能读到长期凭据仍是已接受的风险。需要更强隔离时，按原方案 A 把 refresh token 迁入 HttpOnly Cookie，迁移需另立 ADR。
- 自动续期后的会话 `auth_method=RefreshToken`。按既有[自助改密规则](../../src/ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)，用户要先用账号密码重新登录才能改密；这个规则不变，只是触发得更频繁。
- 退出仍只清除本站点浏览器凭据，不调用 SignaCore 撤销。服务端撤销、全站退出和有效期调整仍由 SignaCore 负责，不在本决定内。
- 无数据库、配置或部署变化。先部署三个 Portal 后端，再部署前端；回滚时先回滚前端，后端新增端点可以保留，也可以一起移除。
