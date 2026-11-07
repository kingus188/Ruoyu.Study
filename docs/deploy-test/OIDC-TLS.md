# Identity / Admin 独立可信 TLS 入口

> Ruoyu.Admin 已按 [ADR-0030](../adr/0030-portal-hosted-administration.md) 停用，`15444 → Admin:5020` 一路不再有上游；本文保留为历史运行合同。

此入口为55.10提供独立HTTPS测试origin：`15443 → Identity:5002`、`15444 → Admin:5020`。现有HTTP服务、80/443、issuer、App注册及认证开关保持原部署。TLS可用后仍须由 [IKJ8MO](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKJ8MO) 完成真实issuer/consumer迁移与Admin OIDC启用；外部 [Ruoyu.Admin #41](https://github.com/philfanzhou/Ruoyu.Admin/issues/41) 的UI/登录验收不由此入口替代。

## 部署输入

要求 Debian/Linux、Python3、OpenSSL、curl和Docker。固定镜像：`nginx@sha256:df221db836e1754089190208cee7eeda94f233197056426eda74a43ab1abeac2`。可显式指定另一个审核过的nginx digest，拒绝floating tag。执行完整仓库的 `docs/deploy-test/scripts/start-oidc-tls-proxy.sh`；它依赖相邻Python实现和`nginx/oidc-tls.conf.template`，不能只复制单个shell文件。

证书链文件、叶私钥、受信CA文件由部署者保管，不放仓库；目录0700、私钥0600。leaf必须有匹配公共host的SAN、serverAuth EKU、有效期和匹配私钥，链必须被给定CA验证。非匹配链/SAN、过期、弱配置输入、权限错误等在旧实例切换前失败，只输出固定阶段码。

独立测试CA与IP leaf示例（部署者可自主在repo外生成，正式调用方需明确接受其trust）：

```bash
umask 077
mkdir -p /srv/ruoyu-oidc-tls-inputs
chmod 700 /srv/ruoyu-oidc-tls-inputs
cd /srv/ruoyu-oidc-tls-inputs
openssl req -x509 -newkey rsa:2048 -nodes -keyout ca.key -out ca.crt \
  -days 365 -subj '/CN=Ruoyu isolated test CA'
openssl req -newkey rsa:2048 -nodes -keyout server.key -out server.csr \
  -subj '/CN=192.168.55.10'
printf 'subjectAltName=IP:192.168.55.10\nextendedKeyUsage=serverAuth\nbasicConstraints=CA:FALSE\n' > extensions
openssl x509 -req -in server.csr -CA ca.crt -CAkey ca.key -CAcreateserial \
  -out server.crt -days 90 -extfile extensions
chmod 600 ca.key server.key
```

CA私钥不挂到proxy或caller；proxy仅挂叶证书/私钥，caller仅获得公开CA或bundle。带中间CA时`server.crt`提供leaf-first完整链。

## 启动、幂等与回退

从目标机仓库运行（有无sudo按该Docker访问权限选择`--docker-sudo`）：

```bash
bash docs/deploy-test/scripts/start-oidc-tls-proxy.sh start --docker-sudo \
  --deployment-dir /srv/ruoyu-oidc-tls-runtime \
  --cert /srv/ruoyu-oidc-tls-inputs/server.crt \
  --key /srv/ruoyu-oidc-tls-inputs/server.key \
  --ca /srv/ruoyu-oidc-tls-inputs/ca.crt \
  --public-host 192.168.55.10 \
  --identity-upstream 192.168.55.10:5002 --admin-upstream 192.168.55.10:5020 \
  --identity-port 15443 --admin-port 15444
```

runtime目录首次必须不存在或为空，已有目录要求0700。launcher拥有marker、锁、state及generation快照；不接管任何同名无owner标签容器。首次材料/输入拒绝不操作业务服务；端口占用时保留现有TLS实例。candidate先完成真实nginx配置验证，再停止自己的旧实例并启动新实例，两个匿名health均成功后保存新state，保留一个旧实例供回退。同输入且已有实例运行时只验证health并返回`UNCHANGED`，不重建容器。私钥/证书按generation快照挂载，替换输入不会破坏旧实例的回退材料。

candidate启动/health失败或SIGTERM/SIGINT取消会移除自己的candidate、恢复自己的旧实例和state；没有旧实例则只清理自己的candidate。取消可对launcher PID执行`kill -TERM <pid>`，等待它报告`CANCELLED`（130）后核验旧实例健康；不要用SIGKILL期待自动恢复。出现`RESTORE`/`STATE`失败时保留现场，核对runtime的state、owner标签与两个health后再恢复，不删除共享容器或业务数据。

```bash
# 回到最近一版自己的TLS实例；无previous则显式失败
bash docs/deploy-test/scripts/start-oidc-tls-proxy.sh rollback --docker-sudo \
  --deployment-dir /srv/ruoyu-oidc-tls-runtime
# 只移除该runtime拥有的active/previous TLS容器，保留输入与快照
bash docs/deploy-test/scripts/start-oidc-tls-proxy.sh stop --docker-sudo \
  --deployment-dir /srv/ruoyu-oidc-tls-runtime
```

重新start可恢复入口，不能用stop清理其他业务容器。已被引用的generation和部署私钥保留，部署者负责材料有效期与经过核对的过期快照清理。

## 转发与日志边界

两服务器分别使用固定经过校验的upstream和Host，proxy_pass不带URI、不rewrite。method/body、原始percent encoding/重复query、状态、Set-Cookie和安全响应header保持。删除客户端Forwarded、X-Forwarded-Host，X-Forwarded-For/Real-IP与Proto由边缘重建。TLS仅1.2/1.3；access关闭、error送`/dev/null`，launcher只输出阶段码，不记录query/body/token/cookie/referer。诊断依靠健康、证书public指纹、容器状态和固定错误阶段，不启用原始请求日志。

上游业务自身仍须保证不记录授权码等敏感请求。此proxy不会把discovery/issuer/token/cookie-domain重写成虚假的HTTPS身份信任，也不修改业务上游日志配置。

## 客户端可信验证

```bash
curl --noproxy '*' --cacert /srv/ruoyu-oidc-tls-inputs/ca.crt \
  https://192.168.55.10:15443/health/live
curl --noproxy '*' --cacert /srv/ruoyu-oidc-tls-inputs/ca.crt \
  https://192.168.55.10:15444/health
# SPA与deep route只证明匿名入口可达
curl --noproxy '*' --cacert /srv/ruoyu-oidc-tls-inputs/ca.crt \
  https://192.168.55.10:15444/smoke/deep/route
```

.NET caller使用自己的只读bundle（系统roots+部署CA）和进程`SSL_CERT_FILE`；默认HttpClient验证链、SAN和有效期。禁止`-k`、证书验证callback或降低Production环境。浏览器在独立测试容器/账号自己的NSS数据库导入公开CA，首次未知CA拒绝、导入后受信，未使用ignore-certificate-errors；不更改真实用户HOME或全局trust。可执行fixture与browser验证见 [部署验证入口](../../tests/deployment/oidc-tls/README.md)。

## 后继启用差额

[隔离真实provider](./IsolatedOidcProvider.md) 复用本能力，以25443/25444和专属network承载独立真实issuer/Code probe。launcher可选 `--network <已有网络>` 与 `--ip <专属IPv4>`；固定IP只给正式proxy，配置validator使用同网络自动地址，不抢占旧proxy地址。网络/IP纳入generation指纹，默认省略保持既有15443/15444入口行为。网络所有权和精确KnownProxies由provider owner校验管理。该环境只证明非生产真实provider合同，不替代消费方迁移。

现有Identity签发/discovery仍可能是HTTP5002。Admin要求 `Authority == discovery.issuer == token.issuer` 且Production callback为精确HTTPS，因此仅加反代不能完成OIDC登录。后继需显式迁移SignaCore issuer/public_base，登记实际proxy来源的KnownProxies并核验For/Proto，更新各caller trust及旧issuer兼容窗口，配置ADMIN PerApplication/Confidential code策略和精确redirect URI、Admin OIDC/session和UI，再做真实code E2E与回退。当前gateway/旧Portal与业务credential不在本TLS任务里升级。
