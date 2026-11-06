# 测试策略

## 测试层级

### 单元测试

验证独立类、领域服务、控制器、验证器和状态机。外部服务使用 Mock，数据库优先使用 InMemory；这是快速、稳定的默认回归层。

### 集成测试

验证 WebHost、HTTP/gRPC 适配、数据库访问和 OSS 测试替身。测试基础设施位于 `tests/integration/src/`，解决方案入口为 `Ruoyu.Study.IntegrationTests.sln`。

### 端到端测试

生产同构测试环境的 E2E 位于 [`tests/e2e/`](../../e2e/)，一个业务 case 一个 Python 文件，共享客户端只放在 `tests/e2e/lib/`。它们不启动 Mock 服务，也不自动清空共享数据库。

保留的跨服务 case：

1. 单图上传、管理员分配、教师审核通过，以及 OSS/上传记录收敛。
2. 审核退回，以及 OSS 回迁、错题删除和退回记录。
3. 三图合并为一个错题、`sourceRegions` 和审核后的 OSS 迁移。
4. 无学生账号经 User Portal 管理端（ADR-0030）创建并绑定学生后，User Portal 登录返回学生关系。

删除的旧 case：

- 多学科筛选：科目解析、权限过滤和 BFF 过滤已有 UT，旧脚本未增加必要的系统级断言。
- DocLibrary JWKS 参考场景：Cookie、JWKS、角色边界和错误 Token 已由 DocLibrary 认证 UT 覆盖。

## 覆盖边界

编译只能证明代码可构建，UT 只能证明被隔离的组件行为；真实 JWT、服务间 HTTP、后台 Worker、数据库持久化和 OSS 路径迁移仍需要 E2E。反过来，单个控制器过滤、角色解析、Cookie 属性和状态机分支不应重复堆入 E2E。

## 执行约定

```bash
# 单元测试与集成测试
dotnet test --configuration Release

# 生产同构环境 E2E（case04 的管理端会话夹具按 tests/e2e/README.md 的导出说明准备）
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04：User Web 前的 HTTPS 入口（管理端 /console/）
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

管理端凭据不使用密码环境变量：先在 `E2E_CONSOLE_URL` 的 `/console/` 完成 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../../tests/e2e/README.md) 导出受限会话夹具。

E2E case 运行前应确认测试环境容器已经由部署脚本启动，运行后只清理本 case 创建的数据。不要把密码、Token、AppSecret 或数据库凭据提交到仓库。
