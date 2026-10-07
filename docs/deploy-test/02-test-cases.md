# E2E 用例决策

生产同构环境的可执行 E2E case 统一维护在 [`tests/e2e/`](../../tests/e2e/)，每个 case 一个文件，共享 HTTP 客户端只放在 `tests/e2e/lib/`。

## 保留的跨服务 case

| Case | 覆盖范围 | 不能由编译/UT替代的原因 |
|------|----------|------------------------|
| [`01-upload-worker-approve.py`](../../tests/e2e/cases/01-upload-worker-approve.py) | 学生登录、图片上传、Mistake Worker、教师审核通过、OSS 迁移和记录收敛 | 需要真实 JWT、多个 HTTP 服务、后台 Worker、数据库和 SeaweedFS 同时参与 |
| [`02-upload-worker-reject.py`](../../tests/e2e/cases/02-upload-worker-reject.py) | Worker 产出、教师退回、OSS 回迁、错题删除和退回记录恢复 | 需要验证跨服务补偿动作和最终持久化状态 |
| [`03-multi-image-review.py`](../../tests/e2e/cases/03-multi-image-review.py) | Worker 多图片分组、`sourceRegions`、OSS 迁移和审核后清理 | 需要验证多图片数据在 User → Student → Mistake → Teacher 链路中的一致性 |
| [`04-admin-bind-student.py`](../../tests/e2e/cases/04-admin-bind-student.py) | 无学生账号、Admin 创建并绑定学生、User Portal 登录返回学生关系 | 需要验证 Admin → Student → User Portal 的真实持久化链路，覆盖账号绑定回归 |

## 删除或降级的旧检查

| 旧检查 | 处理 | 原因 |
|---------|------|------|
| 多学科教师筛选 | 删除 E2E | 科目解析、权限判断和 BFF 过滤已有 UT；旧 E2E 没有增加有价值的跨服务断言 |
| DocLibrary JWKS 参考场景 | 删除 E2E | Cookie、JWKS、角色边界和错误 Token 已由认证 UT 覆盖 |
| T1 登录冒烟 | 不单独保留 | 四个保留 case 已经真实登录管理员、学生和教师；重复登录检查没有额外业务断言 |
| T2 门户可达性 | 降为部署健康检查 | 它是端口/容器运维检查，不是业务 E2E；编译或 UT 也不能替代，但不应和业务 case 混在一起 |
| T3 Admin BFF 泛化端点冒烟 | 删除重复检查 | 保留 case 已覆盖 Admin 认证和按上传记录查询链路，单纯 HTTP 200 检查应由部署健康检查处理 |
| T4 图片上传链路 | 合并到 Case 01/03 | 原脚本只检查服务存活，完整业务链路由保留 case 实际验证 |
| T5 Mistake 冒烟 | 合并到 Case 01/02/03 | 原脚本只检查服务存活，审核业务由保留 case 验证 |
| T6/T7/T10 服务健康与基础设施探测 | 保留为部署运维检查 | 这些检查验证服务和依赖是否启动，不代表应用业务正确；不再作为业务 E2E case |
| T8 Refresh Token 轮换 | 删除本仓库 E2E | 逻辑属于独立 Identity 仓库，应由 Identity 自身测试负责；Ruoyu 端只在真实登录链路中验证 token 可用 |
| T9 学生列表分页/年级枚举 | 删除 E2E | BFF 代理、分页结构和枚举映射已有控制器/代理 UT；旧检查只断言 HTTP 200 |

旧的 `run-all-tests.sh` 聚合脚本已删除。它把健康检查和业务 E2E 混在一起，并依赖旧的容器网络与重建流程，不适合当前已运行的生产同构测试环境。

## 执行约定

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_URL=https://192.168.55.10:15444
export E2E_ADMIN_SESSION_FILE=/outside-repository/admin-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，Admin 入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

Admin 侧凭据不再使用密码环境变量：先在 `E2E_ADMIN_URL` 完成 Hosted 登录并按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 导出受限会话夹具。

测试脚本只清理本次创建的错题、上传记录和学生；不得在测试期间同时手工操作同一测试账号，也不得提交任何凭据。
