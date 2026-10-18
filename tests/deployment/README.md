# 部署边界验证

- `smoke-service-identity.py`：本地两个独立进程运行 Student 生产 HTTP 路由/PG 仓储和 Mistake 生产 signer/client；生成临时私 CA、由 .NET 进程专用 CA bundle 真正验证 HTTPS，完成兼容→strict→双 key→撤旧→回退及业务幂等。需要 .NET 10、OpenSSL、curl 和 Python 3。显式设置 `STUDENT_SCAN_TEST_CONNECTION` 为专用可丢弃 PostgreSQL admin 连接（可建库/删库），脚本只创建/删除随机 `service_identity_smoke_*` 库；禁止指向共享业务环境。运行 `python3 tests/deployment/smoke-service-identity.py`。

该演练不修改真实部署开关、全局信任、业务数据库或 Identity 配置。Student 与 Mistake 的普通测试仍分别在各自 solution 执行；跨服务 harness 不进入 Mistake 最小源码闭包。

- [Mistake真实OIDC严格Local运行验证](../../src/services/ruoyu.mistake/docs/development/IsolatedDeployVerification.md)：07入口显式 `--strict-fixture`，helper `strict_local_probe.py`，输入与代理门禁 `python3 tests/deployment/test_strict_local_probe.py`；真实provider/PG/S3矩阵必须实际运行，静态门禁不代替运行验收。

- [Student-enabled Local/Platform 真实运行](../../src/services/ruoyu.mistake/docs/development/IsolatedDeployVerification.md#显式-student-enabled-两模式运行)：07显式 enabled fixture +固定Seaweed，真实Student与双PG、normalTLS/CodeS256/RS256、生产worker与完整故障/恢复矩阵；`enabled_runtime_probe.py`、`runtime_transport.py`、`RuntimeSchemaFixture` 仅支持这一受控部署入口。`RuntimeSchemaFixture` 命令：`count` 输出程序集中的迁移数 N（不连数据库）；`seed V`（1 ≤ V ≤ N，仅空库）停在第 V 条；`down V` 把从当前最后一条到第 V 条的回退脚本放在单个事务中执行，任一 Down 被拒绝则历史与结构完全不变。成功输出 `PASS exact owned schema operation` 并退出 0，否则输出 `FAIL ...` 并退出 1，不打印连接串或提供方异常。探针通过 `count` 取得 N，启动后要求历史为 N 条，`upgrade_restore` 播种 1..N 并要求升级后为 N 条；新增迁移时 fixture 与探针无需修改。

- `python3 tests/deployment/test-register-apps-bearer.py -v`：运行完整注册脚本，对照 SignaCore 0.1.16 管理 Bearer 与设置响应合同的隔离 HTTP 替身，验证读写鉴权、退出撤销、临时文件权限、Lexarbor 收敛与重跑、ADMIN 状态保持和凭据掩码。它不替代测试机的实际注册、登录及持久化验收。
