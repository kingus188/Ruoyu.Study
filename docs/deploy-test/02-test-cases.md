# E2E 用例决策

生产同构环境的可执行 E2E case 统一维护在 [`tests/e2e/`](../../tests/e2e/)，每个 case 一个文件，共享 HTTP 客户端只放在 `tests/e2e/lib/`。

## 保留的跨服务 case

| Case | 覆盖范围 | 不能由编译/UT替代的原因 |
|------|----------|------------------------|
| [`01-upload-worker-approve.py`](../../tests/e2e/cases/01-upload-worker-approve.py) | 受控身份图片上传、Mistake Worker、教师批准、来源/目标字节及原交接回执 | 需要真实 JWT、多个 HTTP 服务、后台 Worker、数据库和 SeaweedFS 同时参与 |
| [`02-upload-worker-reject.py`](../../tests/e2e/cases/02-upload-worker-reject.py) | Worker 产出、教师退回、本次操作的持久回执、确切返回记录和保留历史 | 需要验证跨服务恢复和准确的最终持久化结果 |
| [`03-multi-image-review.py`](../../tests/e2e/cases/03-multi-image-review.py) | Worker 多图片分组、原 `sourceRegions`、完整目标字节和历史交接 | 需要验证多图片数据在 User → Student → Mistake → Teacher 链路中的一致性 |
| [`04-admin-bind-student.py`](../../tests/e2e/cases/04-admin-bind-student.py) | 无学生账号、Admin 创建并绑定学生、User Portal 登录返回学生关系 | 需要验证 Admin → Student → User Portal 的真实持久化链路，覆盖账号绑定回归 |

## 删除或降级的旧检查

| 旧检查 | 处理 | 原因 |
|---------|------|------|
| 多学科教师筛选 | 删除 E2E | 科目解析、权限判断和 BFF 过滤已有 UT；旧 E2E 没有增加有价值的跨服务断言 |
| DocLibrary JWKS 参考场景 | 删除 E2E | Cookie、JWKS、角色边界和错误 Token 已由认证 UT 覆盖 |
| T1 登录冒烟 | 不单独保留 | 01–03 使用受控签名身份，04 可选抽查真实登录；共享浏览器登录不是代码前置 |
| T2 门户可达性 | 降为部署健康检查 | 它是端口/容器运维检查，不是业务 E2E；编译或 UT 也不能替代，但不应和业务 case 混在一起 |
| T3 Admin BFF 泛化端点冒烟 | 删除重复检查 | Worker 直接消费 Student/Mistake/Teacher 合同；可选 case04 检查 Admin，HTTP 200 不代替业务断言 |
| T4 图片上传链路 | 合并到 Case 01/03 | 原脚本只检查服务存活，完整业务链路由保留 case 实际验证 |
| T5 Mistake 冒烟 | 合并到 Case 01/02/03 | 原脚本只检查服务存活，审核业务由保留 case 验证 |
| T6/T7/T10 服务健康与基础设施探测 | 保留为部署运维检查 | 这些检查验证服务和依赖是否启动，不代表应用业务正确；不再作为业务 E2E case |
| T8 Refresh Token 轮换 | 删除本仓库 E2E | 逻辑属于独立 Identity 仓库，应由 Identity 自身测试负责；Ruoyu 端只在真实登录链路中验证 token 可用 |
| T9 学生列表分页/年级枚举 | 删除 E2E | BFF 代理、分页结构和枚举映射已有控制器/代理 UT；旧检查只断言 HTTP 200 |

旧的 `run-all-tests.sh` 聚合脚本已删除。它把健康检查和业务 E2E 混在一起，并依赖旧的容器网络与重建流程，不适合当前已运行的生产同构测试环境。

## 执行约定

本机代码验证不需要共享登录环境：

```bash
python3 -m unittest tests.e2e.test_worker tests.e2e.test_admin_session
```

受控 Worker 实跑由调用者预建自有学生、科目 1 教师关系和受信签名身份，通过仓外受限 `E2E_WORKER_IDENTITY_FILE` 提供服务 origins 与分用途 token：

```bash
export E2E_WORKER_IDENTITY_FILE=/outside-repository/worker-identity.json
bash tests/e2e/run.sh  # 默认 01–03，不包含外部 Admin
```

材料格式、短期 token 更新、TLS、准确持久回执与清理边界统一见 [E2E 运行说明](../../tests/e2e/README.md)。真实 PG/S3/Student 联合测试与本机 HTTP 回归分别记录，后者不声称真实提供方通过。缺共享 E2E 不阻止代码验收。

`04-admin-bind-student.py` 仅为可选外部 Admin 部署抽查，显式选择后才使用普通 Hosted 会话与 Cookie/CSRF。Worker 历史永久保留，脚本报告精确 `RETAINED` ID，不尝试删除受管来源、错题或返回记录，也不 reset-status。测试期间不得手工操作同一测试账号，不得提交凭据。
