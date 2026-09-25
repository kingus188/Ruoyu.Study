# 生产同构测试环境 E2E

这组测试只访问已经运行的生产同构测试环境（当前为 `192.168.55.10`）。它不负责构建镜像、启动容器、停止容器、清空数据库，也不创建 Docker 网络。

## Case 取舍

| Case | 处理 | 原因 |
|------|------|------|
| `01-upload-worker-approve.py` | 保留 | 覆盖真实登录、User → Student → Mistake Worker → OSS、Teacher 审核通过和状态收敛 |
| `02-upload-worker-reject.py` | 保留 | 覆盖 Worker 产出、教师退回、OSS 回迁、错题删除和退回上传记录 |
| `03-multi-image-review.py` | 保留 | 覆盖 Worker 多图分组、`sourceRegions` 序列化、OSS 迁移和记录清理 |
| `04-admin-bind-student.py` | 保留 | 覆盖无学生账号经 Admin 创建并绑定学生后，User Portal 登录返回学生关系。Admin 已迁出为外部仓库（见下），本 case 跨仓库验证该契约 |
| 原 `04-multi-subject-teacher` | 删除 | 科目解析、权限过滤和 BFF 过滤已有 UT；旧 E2E 没有提供额外的跨服务断言 |
| 原 `07-doclibrary-jwks-auth` | 删除 | DocLibrary Cookie/JWKS、角色边界和错误 Token 已由认证 UT 覆盖 |

UT 仍然负责单个类、控制器、状态机和错误分支；这里仅保留需要真实 JWT、HTTP、数据库、后台 Worker 或 OSS 同时参与的链路。

当前实现由 `ruoyu.mistake` 的 `UploadPollingWorker` 处理 Student 的 Processing 上传记录；旧的 status=3 等待和 `complete-review` 聚合接口已不再作为 E2E 前置。case 会按需为测试教师临时补充 Worker 默认科目 1，并在结束时撤销这条临时授权。

## 运行

测试凭据不写入仓库。示例：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_PASSWORD='测试环境管理员密码'
export E2E_STUDENT_PHONE='测试学生手机号'
export E2E_TEACHER_PHONE='测试教师手机号'

# 全部保留 case
bash tests/e2e/run.sh

# 单独运行一个 case
python3 tests/e2e/cases/01-upload-worker-approve.py
```

默认端口为 Admin `5020`、User `5003`、Teacher `5004`、Student `5005`、Mistake `5007`；特殊部署可用 `E2E_*_URL` 覆盖。验证码默认使用测试环境约定的 `666666`，可用 `E2E_SMS_CODE` 覆盖。

Admin Portal 已于 [ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md) 迁出为独立仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)，本仓库不再构建它，E2E 对它**没有任何代码依赖**（`lib/client.py` 全部经 HTTP 访问已部署实例）。E2E 与 Identity、StructaDoc 的处理方式一致：把它当作**已部署的外部依赖**，通过 `E2E_ADMIN_URL` 访问。镜像来自该仓库 CI 的 GHCR 官方发布：`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `ghcr.io/philfanzhou/ruoyu.admin:latest` 启动（`RUOYU_ADMIN_IMAGE` 可固定具体版本）。⚠️ **全部 case**（不只 `04-admin-bind-student.py`）都经 Admin API 做准备与断言（`admin_login`、教师科目授权、按上传查询错题、清理），且 `E2E_ADMIN_PASSWORD` 是构造客户端的必填凭据——Admin 未部署时整个套件都无法运行。

每个 case 都记录自己的错题和上传记录，只清理本次新增数据；若使用的是已有学生，不会删除该学生及其既有数据。测试运行期间不要同时在测试环境手工操作同一测试账号。
