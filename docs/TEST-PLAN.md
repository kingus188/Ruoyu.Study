# 自动测试验收契约

> 本档作为远程 Debian 测试环境下自动测试的**验收契约**，是 AI 执行测试的对照基线。
> 任何不在本档范围内的功能变更不纳入本次自动测试验收。

## 测试范围

### 纳入自动测试的服务（7 个微服务 + 全部 BFF）

| 服务 | 服务类型 | 自动测试重点 | 参考文档 |
|------|---------|-------------|---------|
| **ruoyu.common** | 共享库 | S3OssService / DatabaseInitializer 基础能力 | `src/services/ruoyu.common/docs/` |
| **ruoyu.student** | 微服务 | gRPC 接口、去重/哈希、上传下载 | `src/services/ruoyu.student/docs/modules/` |
| **ruoyu.mistake** | 微服务 | 审核流程、OSS 迁移一致性、process_log 迁移验证 | `src/services/ruoyu.mistake/docs/modules/` |
| **ruoyu.homework** | 微服务 | 作业 CRUD、Subject 过滤 | `src/services/ruoyu.homework/docs/modules/` |
| **ruoyu.questionBank** | 微服务 | Search/KnowledgeService 循环依赖检测 | `src/services/ruoyu.questionBank/docs/modules/` |
| **ruoyu.vocabulary** | 微服务 | **仅 GetWordsAsync 外的其余接口**（HR-01 标注：未实现，不测试） | `src/services/ruoyu.vocabulary/docs/modules/` |
| **ruoyu.doclibrary** | 微服务 | 文档上传/下载/转换 | `src/services/ruoyu.doclibrary/docs/modules/` |
| **QuantumZhou.Identity** | 身份服务 | 鉴权/JWT/用户注册 | `src/services/QuantumZhou.Identity/docs/` |
| **门户 BFF** (3) | 前端代理 | 端到端 HTTP 请求 | `src/user_portal/`, `src/teacher_portal/`, `src/admin_portal/` |

### 基础设施依赖（必须启动）

| 依赖项 | 访问方式 | 备注 |
|--------|---------|------|
| PostgreSQL | `postgres:15.17-alpine3.22` + volume | 所有微服务共用，启动脚本在 `script/env-script/01-postgres/start.sh` |
| SeaweedFS | S3 兼容对象存储 | 文档/图片上传，`script/env-script/02-seaweedfs/` |
| OpenSearch | 搜索服务 | 题目搜索，`script/env-script/03-opensearch/` |
| Consul | 服务发现 + KV 配置 | `script/env-script/06-consul/`，接入细节见 `docs/env/consul.md` |
| Loki + Grafana | 日志/监控（测试可选） | `script/env-script/04-loki/`, `05-grafana/` |

---

## 验收标准

### 通用验收规则（跨服务）

| 维度 | 通过条件 | 失败条件 |
|------|---------|---------|
| 服务启动 | 容器进入 running 健康状态，gRPC/HTTP 端口监听 | 启动失败、crash loop、端口未监听 |
| 健康检查 | health check 端点返回 2xx 或 OK | 健康检查超时或返回错误 |
| gRPC 调用 | 合法请求返回正确响应，错误请求返回对应 gRPC status | 返回 Internal、Unhandled Exception |
| 服务间调用 | 跨服务 RPC 链路畅通（Consul 注册 + 发现成功） | 服务发现失败、连接超时 |
| 数据持久化 | 写入后可读回，重启后数据不丢 | 数据丢失、DB 迁移失败 |

### 按服务验收细则

**ruoyu.student**
- 文件去重流程：上传相同文件哈希时返回已有记录，不重复存储
- ⚠️ 已知限制（HR-02 B）：测试不使用大文件（> 50MB），避开 stream.ReadAsync 的边界
- ⚠️ 已知行为（HR-03 B）：下载失败时"哈希存在但文件不存在"属预期，不作为 bug

**ruoyu.mistake**
- ✅ HR-01 A（已批复纳入测试）：部署后**自动验证** `process_log` 表 `student_id` 列存在、EF Core 迁移记录与表结构一致
- 审核通过/驳回流程：OSS 文件迁移完成后，DB 状态同步变为 Reviewed

**ruoyu.vocabulary**
- ⚠️ **Vocabulary.GetWordsAsync 不在自动测试范围**（HR-01 标注：逻辑未实现，返回空列表）
- gRPC 错误场景测试需设容差（HR-03 B）：异常统一包装为 Internal 属已知行为，不作为 bug

**ruoyu.homework**
- 作业创建/更新：Subject 字段设为 0 不会出现异常（当前业务无清零需求，HR-04 C）

---

## 已批复的 Known Issues（不作为失败项）

以下 HumanReview 已批复项在自动测试中视为 **Known Issue**，遇到对应行为时不作为失败报告：

| 编号 | 服务 | 测试影响 | 测试应对 |
|------|------|---------|---------|
| HR-02 B | student | 大文件去重可能有静默错误 | 测试文件大小 < 50MB |
| HR-03 B | student | 下载失败时伪造哈希 | 不把"哈希存在文件不存在"当 bug |
| HR-01 C | vocabulary | GetWordsAsync 未实现 | **不测该接口** |
| HR-03 B | vocabulary | gRPC 吞没异常类型 | 错误场景设容差，不检查精确 gRPC status code |
| 其余 40 项 C | 全部 | 代码卫生/性能/规范类 | 不影响功能正确性，均不纳入失败判断 |

> 自动测试遇到上述 Known Issues 时，应在报告中标记为 **⚠️ KNOWN**，而非 **❌ FAIL**。

---

## 环境假设与前置条件

- **测试环境**：Debian 虚拟机，CPU/内存/磁盘不限（建议 ≥ 4C8G，磁盘 ≥ 50G）
- **Docker**：已安装 Docker CLI 及 Docker Compose
- **网络**：可以访问外网拉取 Docker 镜像（PostgreSQL / SeaweedFS / OpenSearch 等）
- **Repo 复制**：测试机已 clone 当前仓库到 `/home/<user>/Ruoyu.Study`（或对应路径）

---

## 验收出口标准

自动测试**整体通过**的条件：

1. ✅ 所有 7 个微服务 + Identity 服务**成功启动并进入 running 状态**
2. ✅ Consol 服务注册成功（所有服务能在 Consul 发现彼此）
3. ✅ 各服务核心 gRPC/HTTP 接口**冒烟用例**通过
4. ✅ ruoyu.mistake HR-01 A：process_log 迁移验证通过
5. ✅ 未产生**未在 Known Issues 列表中**的 FAIL 级异常

---

## 附录：相关文档入口

- 仓库级服务总览：`PROJECT.md`
- Consul 接入方案：`docs/env/consul.md`
- Identity 部署与运维：`src/services/QuantumZhou.Identity/docs/development/Deployment.md`
- 各服务内部模块文档：各服务 `src/services/<name>/docs/modules/README.md`
- 集成测试代码：`tests/integration/`
