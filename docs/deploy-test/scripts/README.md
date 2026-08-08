# 部署脚本说明

这里的脚本只负责在 Debian 目标机上重建镜像、启动服务和注册门户应用，不承载生产同构 E2E。跨服务业务验证统一放在 [`tests/e2e/`](../../../tests/e2e/)。

## 部署

```bash
cd /mnt/data1/Ruoyu.Study
export IDENTITY_REPO_DIR=/mnt/data1/QuantumZhou.Identity
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

脚本会检查 Docker 和基础设施，调用现有的 `00-all.build.sh`、独立 Identity 的 `build.sh` 以及各服务的 `start.sh`。它不会运行 E2E、清空共享数据库，也不会为 E2E 创建 Docker 网络。

## 脚本清单

| 脚本 | 作用 |
|------|------|
| [rebuild-and-test.sh](./rebuild-and-test.sh) | 重建镜像并按依赖顺序启动业务服务 |
| [register-apps.sh](./register-apps.sh) | 注册 Teacher/Assistant Portal 所需的 Identity App 凭证 |

部署完成后，配置测试账号并运行 E2E：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_PASSWORD='...'
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

## 从开发机调用

脚本应在目标机仓库目录内执行：

```bash
ssh <user>@<ip> "cd /mnt/data1/Ruoyu.Study && git pull && bash docs/deploy-test/scripts/rebuild-and-test.sh"
```

不要把脚本复制到 `/tmp` 后执行；脚本依赖仓库根目录的相对路径。不要把密码、Token 或 AppSecret 写入仓库。
