# 远程部署与生产同构 E2E Prompt

将下方内容交给 Agent，并由调用方临时提供 SSH 信息和测试账号；凭据不得写入仓库。

```text
你是一名 DevOps/SRE Agent。请连接目标 Debian 测试机，在仓库目录内完成部署验证。

1. SSH 登录目标机，进入 `/mnt/data1/Ruoyu.Study`，先执行 `git pull`。
2. 阅读 `docs/deploy-test/README.md`、`DEPLOY-AND-TEST.md` 和 `tests/e2e/README.md`。
3. 如果需要重建部署，执行：
   `bash docs/deploy-test/scripts/rebuild-and-test.sh`
   该脚本只负责 build/start，不运行 E2E、不清空数据库、不创建 Docker 网络。
4. 确认服务已经运行后，在当前 shell 临时设置：
   `E2E_BASE_URL`、`E2E_STUDENT_PHONE`、`E2E_TEACHER_PHONE`（可选 `E2E_CA_BUNDLE_FILE`）；只有可选 case04 需要 `E2E_CONSOLE_URL`、`E2E_CONSOLE_SESSION_FILE`，其管理端会话夹具按 `tests/e2e/README.md` 的导出说明准备，不使用密码环境变量。
5. 执行 `bash tests/e2e/run.sh`，或按需执行 `tests/e2e/cases/` 中的单个 case。
6. 汇总每个 case 的输出、容器状态和 Loki/服务日志；不要提交密码、Token、AppSecret 或测试数据。

遇到凭据、网络、服务状态或数据清理边界不明确时停止并报告，不要反复重试或改用自定义 Docker 网络。
```
