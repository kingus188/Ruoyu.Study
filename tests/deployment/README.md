# 部署边界验证

- `smoke-service-identity.py`：本地两个独立进程运行 Student 生产 HTTP 路由/PG 仓储和 Mistake 生产 signer/client；生成临时私 CA、由 .NET 进程专用 CA bundle 真正验证 HTTPS，完成兼容→strict→双 key→撤旧→回退及业务幂等。需要 .NET 8、OpenSSL、curl 和 Python 3。显式设置 `STUDENT_SCAN_TEST_CONNECTION` 为专用可丢弃 PostgreSQL admin 连接（可建库/删库），脚本只创建/删除随机 `service_identity_smoke_*` 库；禁止指向共享业务环境。运行 `python3 tests/deployment/smoke-service-identity.py`。

该演练不修改真实部署开关、全局信任、业务数据库或 Identity 配置。Student 与 Mistake 的普通测试仍分别在各自 solution 执行；跨服务 harness 不进入 Mistake 最小源码闭包。

- [Mistake真实OIDC严格Local运行验证](../../src/services/ruoyu.mistake/docs/development/IsolatedDeployVerification.md)：07入口显式 `--strict-fixture`，helper `strict_local_probe.py`，输入与代理门禁 `python3 tests/deployment/test_strict_local_probe.py`；真实provider/PG/S3矩阵必须实际运行，静态门禁不代替运行验收。

- [Student-enabled Local/Platform 真实运行](../../src/services/ruoyu.mistake/docs/development/IsolatedDeployVerification.md#显式-student-enabled-两模式运行)：07显式 enabled fixture +固定Seaweed，真实Student与双PG、normalTLS/CodeS256/RS256、生产worker与完整故障/恢复矩阵；`enabled_runtime_probe.py`、`runtime_transport.py`、`RuntimeSchemaFixture` 仅支持这一受控部署入口。
