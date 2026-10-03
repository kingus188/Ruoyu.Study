# Mistake 服务身份

Student 使用本地 `MistakeService` scheme 验证 Mistake Host 签发的短期 JWT；不联系 SignaCore、Authority、JWKS 或 Identity 数据库。[ADR-0014](../../../../../../docs/adr/0014-mistake-student-local-service-identity.md) 记录边界与选择。

## HTTP 合同

| 路由 | scope |
|---|---|
| `PUT/GET /api/integrations/mistake/uploads/{recordId}/snapshots/{expectedRevision}` | `uploads.snapshot`（始终认证） |
| `PUT/GET /api/integrations/mistake/uploads/{recordId}/snapshots/{expectedRevision}/handoff` | `uploads.handoff`（始终认证，[条件消费](./SourceHandoff.md)） |
| `GET /api/uploads/processing/scan` | `uploads.scan` |
| `POST /api/students/{studentId}/uploads/returned` | `uploads.return` |
| `GET /api/uploads/returned/{operationId}` | `uploads.return` |
| `GET /api/integrations/mistake/returns/{operationId}/receipt` | `uploads.return`（始终认证，[原载荷回执](./ReturnedReceipt.md)） |
| `POST /api/uploads/{recordId}/remove-processed` | `uploads.remove` |
| `GET /api/integrations/mistake/accounts/{accountId}/students` | `accounts.read` |

只有 RS256、RSA ≥2048、已登记 kid、正确签名/issuer/audience/subject、唯一有效 iat/nbf/exp 和对应 scope 可以访问。寿命 `exp-iat` 必须为 1–60 秒，iat 不得晚于当前时间加 5 秒，nbf/exp 验证容许 5 秒偏差。默认 issuer=`urn:ruoyu:mistake`、audience=`urn:ruoyu:student-integration`、subject=`ruoyu.mistake`，可配置为双方相同的非空无空白值。scope 为空格分隔能力集合。未知 kid 不尝试其他 ring 钥匙，用户 admin 角色不授予服务能力。

未认证或非法令牌返回 401 和固定 `{success:false,message:...}` JSON，合法主体缺 scope 返回 403；业务仓储与 OSS 均不执行。固定错误响应不包含 token/key/验签细节，保持 Mistake 退回客户端的结果未知分类。旧 scan/returned 创建/旧 returned 回查/remove 路由只在 `Student:Integration:Mistake:RequireAuthentication=true` 时要求认证，默认 false 是兼容窗口。专用 accounts、[历史退回回执](./ReturnedReceipt.md)、[来源交接](./SourceHandoff.md)与[来源快照](./SourceSnapshot.md)路由始终认证，未装 ring 时返回 401。原 `GET /api/accounts/{accountId}/students` 的 Portal 合同保持原样。

## 启动快照

| `Student:Integration:Mistake:` 后缀 | 说明 |
|---|---|
| `SourceSnapshots:Enabled` | 默认 false；true 无 ring 启动失败，两个路由始终认证，禁用后 GET/guards 仍有效 |
| `SourceHandoffsEnabled` | 默认false、严格bool；true无ring失败，新消费关闭后历史GET/同canonical重放仍有效 |
| `RequireAuthentication` | 默认 false，显式布尔；true 无 ring 启动失败 |
| `Issuer` / `Audience` / `Subject` | 上述固定默认值；显式空值非法 |
| `PublicKeys:<index>:KeyId` | 唯一，1–128 个字母、数字、`.`、`_`、`-` |
| `PublicKeys:<index>:PublicKeyPath` | PEM RSA 公钥文件路径 |

错误的开关、重复/非法 kid、缺文件、私钥混入、弱公钥等均启动失败，只报配置键。配置/文件变更须重启，不允许运行中静默降级。传输、部署和轮换见 [部署文档](../../development/Deployment.md)。调用方签发与兼容策略见 [Mistake 集成](../../../../ruoyu.mistake/docs/Integration/Student.md)。

## 验证

Student `MistakeServiceAuthenticationHttpTests` 在真实 Kestrel 上逐条检查五路由拒绝矩阵与业务零调用、scope、Portal 兼容、缺 ring、配置失败与轮换。跨服务 [TLS 演练](../../../../../../tests/deployment/README.md) 使用两个独立进程、生产路由/仓储、真实 PostgreSQL 与受信任临时 CA，验证 strict 切换、Returned 幂等/冲突/回查、墓碑及 key overlap/撤旧/回退。密钥和 JWT 仅在临时部署目录/内存，不提交或打印。
