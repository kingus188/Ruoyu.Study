# 独立 TLS 入口验证

部署与证书责任由 [OIDC-TLS.md](../../../docs/deploy-test/OIDC-TLS.md) 承载。本目录的 fixture 不需要共享库或用户凭据，不修改真实 issuer、应用注册、全局 trust 或业务容器。

- `bash tests/deployment/test-oidc-tls-proxy.sh`：真实 OpenSSL 材料校验，fakeDocker 状态机覆盖输入拒绝、owner、占用端口、幂等、config/start/health/rename故障、SIGTERM恢复、显式rollback和stop。
- 构建只用于测试的浏览器镜像：`docker build -f tests/deployment/oidc-tls/browser.Dockerfile -t ruoyu-oidc-tls-browser:fixture tests/deployment/oidc-tls`。APT/Chromium/NSS只安装到该镜像及临时容器，宿主不安装或导入 CA。需要 Docker、网络访问 Debian 软件源。
- `bash tests/deployment/smoke-oidc-tls-proxy.sh --browser-image ruoyu-oidc-tls-browser:fixture`：真实固定 digest nginx + 两个自有临时Docker fixture upstream，随机端口、专用私 CA；curl/.NET默认TLS校验和浏览器 own NSS信任。断言原始method/body/query、状态、cookie及安全header，恶意forwarded输入被重建、日志无canary。需要 .NET 10 SDK/runtime、Python3、curl、OpenSSL和默认Docker bridge；只创建并清理自己的TLS容器、upstream容器和临时fixture。浏览器未运行不能报告完整smoke通过。

真实55.10验证按部署文档执行，保留public证书指纹、镜像digest、健康/回退/stop状态及既有业务资源前后比较。它只能证明TLS入口，不证明OIDC已启用。
