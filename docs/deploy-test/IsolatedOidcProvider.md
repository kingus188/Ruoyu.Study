# 隔离真实 HTTPS OIDC 验证实例

此能力为 [IKJI9B](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKJI9B) 创建 task-owned 的真实 Production SignaCore、PostgreSQL15 与 HTTPS 授权码验证环境。固定 issuer `https://192.168.55.10:25443`，probe callback origin `https://192.168.55.10:25444`。现有共享 HTTP issuer、业务数据库、容器、注册和全局 CA 均不由此 launcher 修改。实例只含合成账号。

本项证明真实 provider 的安装、注册与签发合同；接收器只承接实际 code、验证 state/响应 iss 并服务端兑换，不是 Ruoyu.Admin，不验证 Portal/Admin 会话、管理资源授权或外部 #41 UI，也不代表 [IKJ8MO](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKJ8MO) 整体完成。

## 固定运行边界

| 资源 | 固定输入 |
|---|---|
| SignaCore | `ghcr.io/philfanzhou/signacore@sha256:b3e9403b4c00f2379f35fd0bc182ec3001817ce326898addbe1ac3ca69631c58`，0.1.11-rc.1，源码 `fb3a4a03a931923e76b15710b83664b634b2205e` |
| PostgreSQL | `postgres@sha256:b829a702021452451951dbfb2def91e920f9182cf63ba8e74642e388ad35aef2`，15.18-alpine3.22 |
| Callback runtime | `python@sha256:90744cff8f32887f075c47d747a173ff333e9e98801667af93c357fa9f5e28ff`，Python3.11 slim |
| TLS | 复用 [OIDC-TLS](./OIDC-TLS.md) 的固定 nginx digest/模板/owner 生命周期 |
| 后台管理 | `127.0.0.1:25002 → identity:5002`，独立网络中的 PG、callback8080 均不发布 HTTP 端口 |
| 公开入口 | 25443 identity；25444 此次验证接收器 |

需要 Linux、Python3、OpenSSL、curl、Docker；固定镜像须在目标机可用。不能静默升级到 SignaCore breaking main；缺合同则保留现场并报告具体缺口。Environment 始终 Production。

部署者在仓库外提供有效 leaf-first 证书链、匹配私钥与专属 CA，SAN 必须匹配公开 host，serverAuth EKU、链与有效期由既有 TLS 校验器核验。私钥/所有 secret 文件0600、owner目录0700。CA私钥不挂到任何容器；caller只获得公开 CA，禁止 `-k`、IgnoreTLS、全局 CA 或 Development 绕过。

## 官方安装阶段与幂等

```bash
python3 docs/deploy-test/scripts/isolated_oidc_provider.py start --docker-sudo \
  --deployment-dir /srv/ruoyu-isolated-oidc/runtime \
  --cert /srv/ruoyu-isolated-oidc/inputs/server.crt \
  --key /srv/ruoyu-isolated-oidc/inputs/server.key \
  --ca /srv/ruoyu-isolated-oidc/inputs/ca.crt
```

须复制完整 scripts 目录及相邻 nginx 模板，不能只复制 launcher。owner路径决定专属名称、标签和锁；首次 owner目录不存在或为空，已有目录必须含匹配 marker/state。拒绝非owner资源、资源 ID 不匹配、端口冲突、材料/镜像/配置不匹配或同owner并行启动。端口检查允许 TCP TIME_WAIT，不接管真实 listener。

1. 新 PG/data/config、随机合成密码与两个App secret保存到受限owner文件。SignaCore以运行operator的非root UID访问专属config/data；PG只初始化自己的data目录。官方 `/app/data/bootstrap-apps.json` pre-seed 固定 `ADMIN` 与 `PROBE_OTHER`，不能用随机createApp API冒充固定AppId。
2. GET `/management/v1/status` 在 bootstrap mode 返回 `bootstrap_configuration`；一次性 credential只从自有 Docker日志读入内存。POST `/management/v1/bootstrap` 使用 `X-ServiceMantle-Request:1`、credential及PostgreSQL/serverVersion15/完整connectionString，期望正式201；省略masterKey，由产品生成rootkey与bootstrap文件。
3. 产品自动restart；setup/normal阶段的 `/management/v1/status` 可能是503 phasegate，不能把错误body当bootstrap状态。以正式 GET `/management/v1/setup` 的 `pending/completed` 继续，setup code只读自有日志内存。POSTsetup提交HTTPS publicBaseUrl、allowNonHttpsIssuer=false、jwtAudience及初始合成管理员，期望204。响应失联时fresh phase确认，不重写config或重开Completed。
4. GETsetup Completed可能在旧setup host退出前可见。等待真实ready并验证正常host对再次setup的固定409；切换期间只明确等待503，不将任意错误当成功。没有Completed与真实签发就不能ready。
5. 独立管理Bearer由 `/api/admin/session/bearer/login` 正式签发，仅存内存。GET/POST `/management/v1/settings` 使用guard、Bearer与expectedVersion，`reverse_proxy.known_proxies` 仅信任独立network里专属TLS代理的一个固定IPv4。重启后持久version与 `X-SignaCore-Running-Configuration-Version` 精确一致才继续。旧 `/api/admin/settings` 不适用。
6. GETapps/OIDC全字段回读：Confidential、PerApplication、code、openid/profile、无refresh、唯一callback `...:25444/api/auth/oidc/callback` 与logout `...:25444/api/auth/oidc/logout-callback`；claims callback为空。existing seed只skip，任何不匹配均拒绝，不旋转secret或强改注册。secret可用性以真实Confidential兑换证明，管理GET不泄露secret。普通合成账号经正式管理API创建。
7. 复用专属network TLS入口，真实协议验证通过后才写 `phase=ready` 及安全摘要。重复start复用已有库/config/App，比较subject和JWKS摘要，不重setup、不重seed、不给共享容器发写操作。

管理与OIDC端点仍有真实产品限流。连续跑完整矩阵可能收到429；launcher明确失败，保留状态。等固定一分钟窗口恢复后再执行，不改产品预算、不将限流当验收通过。

## 真协议验证与连接边界

```bash
python3 docs/deploy-test/scripts/isolated_oidc_provider.py probe --docker-sudo \
  --deployment-dir /srv/ruoyu-isolated-oidc/runtime
```

probe是callback容器内真实进程；无HTTP代理。55.10 Docker network到宿主公开端口的hairpin路径可能不可达，因此进程仅把两个明确公开authority的TCP目的地映射到自有proxyIP的443/444。URL、Host、SNI及证书SAN仍使用公开 `192.168.55.10`，CA与有效期走标准SSL验证；issuer/discovery/授权与注册URI保持25443/25444。此映射是验证caller的连接路由，不是metadata重写或系统DNS/trust修改。外部consumer仍须自行证明其实际网络可达与CA信任。

真正 browser HTTP流程使用cookie jar、正式login_handle/防伪cookie/表单、合成身份密码；回调只接受已登记随机state与精确响应iss，服务端以机密client secret和S256 verifier交换真实code。签名验证使用实际JWKS的kid/RSA公钥与RS256完整PKCS1签名，不能只decodeJWT。验证：

- IDtoken typ JWT、issuer、nonce、name/sub、ADMIN aud、5分钟且无role；access typ at+jwt、同sub、ADMIN aud、15分钟且含真实bootstrap admin角色。
- 普通合成账号无admin，另一App有不同aud；这些角色来自实际provider签发，不由mock callback生成。
- 错secret/PKCE/exact redirect、unknownclient、unsupported grant、重放和同时消费同code、真实取消、未知CA与未注册redirect拒绝；最多一组token，不向未注册URI跳转。
- token与敏感页面no-store；state/iss伪造在兑换前拒绝。令牌/code/verifier/password/cookie/rawHTML只在请求内存，不输出或落证据。

成功只输出布尔、subject/JWKS安全摘要，控制入口使用独立随机secret且不返回令牌。callback HTTP只在隔离network；TLS access/error日志关闭。Docker原始日志包含一次码，launcher只在内存读取，不能公开原始日志或转发到共享日志平台。

## 停止、恢复与交接

```bash
python3 docs/deploy-test/scripts/isolated_oidc_provider.py stop --docker-sudo \
  --deployment-dir /srv/ruoyu-isolated-oidc/runtime
```

stop只移除本owner的TLS generation容器并停止自有callback/identity/PG，保留网络、容器ID、PGdata、官方bootstrap/rootkey、secret与证书快照。重新执行相同start即可复启并重新验证；不删除数据库或清理共享业务容器。此固定版本能力的回退是停止自己的入口或复启原owner资源，不支持切换其他provider版本、覆盖rootkey或回滚产品业务行。

SIGTERM/SIGINT失败保留已提交安装状态；首次无运行实例时停自己的资源，既有运行资源保留并记录failed-retained。恢复必须读取state与正式phase，不以提交响应未知推定回滚。SIGKILL不保证自动恢复；不要删除config或重置setup解决未知状态。owner state/数据保留供审计，未完成不得当ready交接。

交接提供确切issuer、CA公开文件路径、owner stop命令、`secrets.json` 中ADMIN secret的受限取用路径（仅授权caller访问，不把值放命令参数/Issue/PR）。后继consumer部署与strict启用仍依ADR0008逐步验收。

## 验证入口与证据

- `python3 tests/deployment/isolated-oidc/test_lifecycle.py`：只用注入Docker/安装边界验证owner、锁、阶段失败/取消、Completed不可重setup、端口冲突、数据/secret保全；不替代真实协议。
- `bash tests/deployment/test-oidc-tls-proxy.sh`：TLS材料/owner/失败恢复/取消与可选network固定IP。
- `python3 -m py_compile docs/deploy-test/scripts/isolated_oidc_provider.py docs/deploy-test/scripts/isolated_oidc_probe.py`；repo quick与文档检查。
- 55.10实测证据必须包括UTC、固定digest、真实phase/版本、协议断言、stop/start的subject/JWKS/注册稳定与现存业务基线前后一致。容器只保存ID/image及Config/HostConfig/完整Mounts摘要；Mounts按Destination排序。共享各DB完整schema/data pg_dump仅在内存计算安全哈希，唯一排除PG15.18两条随机restrict/unrestrict元数据命令；不能忽略业务data差异或回滚真实后台写入。发生差异应保留并报告，不能预称一致。
