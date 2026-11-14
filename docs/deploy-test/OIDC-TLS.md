# Isolated Identity TLS ingress

The launcher exposes SignaCore through a trusted HTTPS test origin on port `15443` and forwards it to port `5002`. The isolated provider probe can explicitly configure a second TLS listener for its callback.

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
  --identity-upstream 192.168.55.10:5002 --identity-port 15443
```

Start with a missing or empty runtime directory. An existing directory must have mode 0700. The launcher keeps an ownership marker, lock, state and per-generation configuration and certificate snapshots. It validates the candidate nginx configuration before replacing its active container. After all configured health checks pass, it records the new state and keeps one previous generation for rollback. An identical running generation is health-checked in place and returns `UNCHANGED`.

A failed start or health check, SIGTERM or SIGINT removes the candidate and restores the previous active generation. On a `RESTORE` or `STATE` failure, inspect the runtime state, ownership labels and each configured health check before recovery.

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

Each configured listener uses a fixed, validated upstream and Host. The proxy preserves the method, body, encoded path, query, response status, cookies and security headers. It strips client-supplied forwarding headers and sets the client address and scheme from the connection. It supports TLS 1.2 and 1.3. Request logging is disabled and launcher diagnostics use fixed stage codes.

上游业务自身仍须保证不记录授权码等敏感请求。此proxy不会把discovery/issuer/token/cookie-domain重写成虚假的HTTPS身份信任，也不修改业务上游日志配置。

## 客户端可信验证

```bash
curl --noproxy '*' --cacert /srv/ruoyu-oidc-tls-inputs/ca.crt \
  https://192.168.55.10:15443/health/live
```

.NET caller使用自己的只读bundle（系统roots+部署CA）和进程`SSL_CERT_FILE`；默认HttpClient验证链、SAN和有效期。禁止`-k`、证书验证callback或降低Production环境。浏览器在独立测试容器/账号自己的NSS数据库导入公开CA，首次未知CA拒绝、导入后受信，未使用ignore-certificate-errors；不更改真实用户HOME或全局trust。可执行fixture与browser验证见 [部署验证入口](../../tests/deployment/oidc-tls/README.md)。

## Isolated OIDC provider probe

The [isolated provider](./IsolatedOidcProvider.md) sets `--callback-upstream` and `--callback-port` together to expose its callback. The launcher checks `/health/live` on Identity and `/health` on the configured callback. It accepts `--network` and an optional dedicated `--ip` for the runtime proxy. The validator uses an automatically assigned address on the same network. Listener ports and network settings participate in the generation fingerprint.

SignaCore owns the issuer advertised in discovery and tokens. Configure the issuer, trusted proxy and exact callback in SignaCore before relying on this HTTPS origin for OIDC.
