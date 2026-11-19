# 远程部署与生产同构 E2E Prompt

Use the SSH destination recorded in the [release and deployment policy](../release-and-deployment.md#test-environment-destination). Supply any required authentication and test-account credentials separately; do not store them in the repository.

```text
你是一名 DevOps/SRE Agent。请连接目标 Debian 测试机，在仓库目录内完成部署验证。

1. Read the test environment destination in `docs/release-and-deployment.md`. Use that designated SSH user/host for the authorized test task and verify service/interruption scope. Locate the actual deployment directory and inspect it, preserving local work; do not assume `/mnt/data1/Ruoyu.Study` exists. Verify the exact candidate commit instead of blindly running `git pull`.
2. Read `docs/deploy-test/README.md`, `DEPLOY-AND-TEST.md` and `tests/e2e/README.md`.
3. 如果需要重建部署，执行：
   `bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test`
   该脚本只负责 build/start，不运行 E2E、不清空数据库、不创建 Docker 网络。
4. 确认服务已经运行后，在当前 shell 临时设置：
   `E2E_BASE_URL`、`E2E_STUDENT_PHONE`（可选 `E2E_CA_BUNDLE_FILE`）；只有可选 case04 需要 `E2E_CONSOLE_URL`、`E2E_CONSOLE_SESSION_FILE`，其管理端会话夹具按 `tests/e2e/README.md` 的导出说明准备，不使用密码环境变量。
5. 执行 `bash tests/e2e/run.sh 04-admin-bind-student.py`。
6. 汇总每个 case 的输出、容器状态和 Loki/服务日志；不要提交密码、Token、AppSecret 或测试数据。

遇到凭据、网络、服务状态或数据清理边界不明确时停止并报告，不要反复重试或改用自定义 Docker 网络。
```
