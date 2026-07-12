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

### ⚠️ 测试数据必须落在独立磁盘（强制规则）

> 这是硬件级别的隔离要求，避免测试数据污染系统盘或影响宿主系统稳定性。

- 测试机需额外挂载一块独立磁盘，格式化为 ext4，挂载到 **`/mnt/data1`**
- **所有与测试相关的数据都必须落在 `/mnt/data1`**，包括但不限于：
  - Docker 数据目录（`/var/lib/docker` 迁移或单独 volume）
  - 容器卷挂载（`script/env-script/*/data/` 等本地数据目录）
  - 仓库 clone 目录（本仓库应 clone 到 `/mnt/data1/Ruoyu.Study`）
  - 日志、临时文件、构建产物
- 禁止在系统盘（`/` 根分区）上落测试数据
- 仓库 fstab 中需用 UUID 条目确保持久挂载，避免重启后挂载点漂移

---

## 验收出口标准

自动测试**整体通过**的条件：

1. ✅ 所有 7 个微服务 + Identity 服务**成功启动并进入 running 状态**
2. ✅ Consol 服务注册成功（所有服务能在 Consul 发现彼此）
3. ✅ 各服务核心 gRPC/HTTP 接口**冒烟用例**通过
4. ✅ ruoyu.mistake HR-01 A：process_log 迁移验证通过
5. ✅ 未产生**未在 Known Issues 列表中**的 FAIL 级异常

---

## AI 接入实战经验（避免踩坑）

> 以下内容来自首次接入测试环境的实际操作教训，是 UI/CLI 交互场景下容易忽略的"最后一公里"问题。

### 0×00 关键结论（先读）

**AI 通过 SSH 接入远程测试机，把公钥写入 `authorized_keys` 这一步，看起来是 30 秒的事，实际操作中会因为"长字符串断行"反复失败。绕圈根因是 AI 一直试图把公钥内联在命令行里，而非用文本编辑器写文件。**

✅ **正确的做法**：用 `nano` 文本编辑器打开 `~/.ssh/authorized_keys`，整行粘贴进去再保存。没有任何折行风险。

❌ **错误做法（全部会折行）**：
- `echo "ssh-ed25519 AAAA...超长..." >> ~/.ssh/authorized_keys`
- `echo "c3No...base64..." | base64 -d > ~/.ssh/authorized_keys`
- `cat << 'EOF' > ~/.ssh/authorized_keys`（公钥嵌入 heredoc 体）
- `tee` / `scp` 等所有把长字符串放在命令行某一行的方式

所有"把公钥编码后塞进命令行"的变招，本质都还是一道长字符串贴在 bash 里，终端一宽就折行。

---

### 0×01 失败复盘：为什么绕了这么多弯

#### 尝试 1：sshpass + 密码直连
- **思路**：本机装 `sshpass`，用 `sshpass -p <密码> ssh ...` 免交互
- **失败原因**：本机（Windows + Git Bash）没有 sshpass/expect/plink，无法安装
- **教训**：不要假设本机有你需要的工具。先 `which sshpass` 检查再规划。

#### 尝试 2：我生成密钥对，让我公钥写进 authorized_keys
- **思路**：我生成一个临时密钥对，把私钥留本机，公钥让用户贴在 VM 的 authorized_keys
- **失败原因**：公钥是 `ssh-ed25519 AAAA...<90+ 字符>...` 格式，贴到 VM 终端时被自动折行
- **教训**：带空格的字符串在命令行中必然被 shell 截断。**不要在命令行里放长字符串**。

#### 尝试 3：base64 编码 + 单行 echo
- **思路**：把公钥 base64 编码，在 VM 内 `echo "<base64>" | base64 -d > authorized_keys`
- **失败原因**：base64 编码后虽然无空格，但仍然很长（约 150 字符），单行 echo 一样被终端折行
- **教训**：无空格的长字符串在命令行里一样会被终端软折行截断。

#### 尝试 4：base64 编码 + heredoc 多行
- **思路**：把 base64 拆成多行短行，用 heredoc 避免折行
- **失败原因**：heredoc 整体作为多行命令粘贴时，内部的长字符串行仍然被终端折行
- **教训**：不仅是单行，**多行命令里任何一行超长都会被折行**。

#### 尝试 5（✅ 最终成功）：用 nano 文本编辑器写文件
- **执行命令**：
  ```bash
  # 步骤 1：在 VM 中用 nano 打开 authorized_keys（新建或覆盖）
  nano /home/<user>/.ssh/authorized_keys
  ```
- **nano 内操作**：
  1. 剪切板粘贴整行公钥（`Ctrl+Shift+V` 或右键粘贴）
  2. `Ctrl+O` 保存 → 回车确认文件名
  3. `Ctrl+X` 退出
- **执行权限命令**：
  ```bash
  chmod 600 /home/<user>/.ssh/authorized_keys
  ```
- **成功原因**：nano 是文本编辑器，粘贴长文本时不会拆分字符。保存后的文件内容是完整单行。
- **教训**：**写文件内容用编辑器，不要用命令行拼字符串**。

---

### 0×02 完整公钥接入流程（可复用版）

下面这套流程经实战验证，复制可用。假设：
- 测试机 IP：`<IP>`
- 测试机用户：`<USER>`
- 测试机 sudo 用户（用于首次修复 .ssh 目录归属）：`<USER>` 自己
- AI 已在本机生成临时密钥对：`/tmp/ruoyu-test-keys/{temp_key, temp_key.pub}`

#### 步骤 A：准备 .ssh 目录（在 VM 中执行）

```bash
mkdir -p ~/.ssh
chmod 700 ~/.ssh
# 如果 .ssh 目录 owner 不对（比如属于 root），用 sudo 修复
sudo chown $(whoami):$(whoami) ~/.ssh
```

#### 步骤 B：用 nano 写入公钥（在 VM 中执行）

```bash
nano ~/.ssh/authorized_keys
```

进入 nano 后：
1. 粘贴下面这行公钥（这行是**AI 给 VM 的公钥**，方向别搞反）：
   ```
   ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIE86KDqIgdx6YsTPfQWvveal1oGpKDQkD2X7NQebEAF9 ruoyu-test-temp-202607120910
   ```
   ⚠️ 具体公钥内容每次 AI 生成密钥对时不同，以 AI 当次提供为准。
2. `Ctrl+O` → Enter 保存
3. `Ctrl+X` 退出

```bash
chmod 600 ~/.ssh/authorized_keys
```

#### 步骤 C：AI 验证私钥登录

```bash
# 在 AI 本机执行
ssh -i /tmp/ruoyu-test-keys/temp_key \
    -o StrictHostKeyChecking=no \
    -o ConnectTimeout=10 \
    <USER>@<IP> \
    'echo "SSH OK" && uname -a && docker --version'
```

#### 步骤 D：善后

- 临时私钥保留在 AI 会话中，不提交 repo、不上传任何位置
- 测试结束后，用户可随时删除 VM 上的对应公钥行：
  ```bash
  nano ~/.ssh/authorized_keys  # 删除对应行保存即可
  ```

---

### 0×03 SSH 方向速查（不要搞反）

```
本机（AI 客户端）                    虚拟机（服务端）
┌────────────────────┐           ┌──────────────────────────┐
│ 私钥：/tmp/.../temp_key │──认证──→│ ~/.ssh/authorized_keys  │
│                    │           │  （存放 AI 的公钥）         │
│ 公钥：xxx.pub 文本   │──传过去──→│                          │
└────────────────────┘           └──────────────────────────┘
```

- 私钥**永远留本机**，不外传
- 服务端只需要公钥
- 方向反了就无法认证

---

### 0×04 关键经验总结

| # | 教训 | 正确做法 |
|---|------|---------|
| 1 | 长字符串（>80字符）不要内联到 bash 命令 | 用 `nano` 文本编辑器写文件 |
| 2 | 不要假设本机有某些工具 | 执行前先用 `which xxx` 检查 |
| 3 | base64/echo/heredoc/tee 都不能避免终端折行 | 文件内容永远用编辑器写 |
| 4 | 不要在命令里"换行显示"来绕过折行 | 终端软折行 ≠ 换行符，shell 仍然截断 |
| 5 | SSH 公钥方向：客户端私钥 → 服务端公钥 | 不要搞反 |
| 6 | `~/.ssh` 目录权限必须 700，`authorized_keys` 必须 600 | 权限不对直接拒绝认证 |
| 7 | 遇到问题后换思路，不要在同一条路上反复尝试变体 | 本质是思路错了，变体解决不了问题 |

---

## 附录：相关文档入口

- 仓库级服务总览：`PROJECT.md`
- Consul 接入方案：`docs/env/consul.md`
- Identity 部署与运维：`src/services/QuantumZhou.Identity/docs/development/Deployment.md`
- 各服务内部模块文档：各服务 `src/services/<name>/docs/modules/README.md`
- 集成测试代码：`tests/integration/`
