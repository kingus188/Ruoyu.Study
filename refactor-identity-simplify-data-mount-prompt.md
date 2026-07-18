# 任务：简化 Identity 启动脚本，统一挂载 data 目录

## 背景

Identity 服务当前 `start.sh` 中存在过度设计的挂载逻辑：

```bash
mkdir -p "$DATA_DIR/master-key"
chown -R 1000:1000 "$DATA_DIR" 2>/dev/null || true

# 当前现状（过度设计）：
# 1. 程序创建 master-key 子目录，脚本却主动 mkdir 提前创建
# 2. 脚本检测 bootstrap-apps.json 文件是否存在，条件构建挂载参数
# 3. master-key 和 bootstrap-apps.json 是两个独立的 -v 挂载
```

**问题**：
- 启动脚本不应该处理业务相关的文件存在性检测逻辑
- `master-key` 是程序启动后自己生成的（[KeyManager](src/services/QuantumZhou.Identity/backend/Host/KeyManager.cs) 检测到文件不存在时自动生成并保存），脚本不需要 `mkdir -p master-key`
- `bootstrap-apps.json` 是外部部署脚本生成的预置文件，程序读取逻辑已经有"文件不存在则跳过"的处理，脚本不需要检测文件是否存在再决定是否挂载
- 两个挂载点（`master-key` 子目录和 `bootstrap-apps.json` 单文件）可以合并为一个 `data/` 目录挂载，程序自己读写目录下的文件

**期望**：
- 启动脚本只挂载一个 `data/` 目录到容器 `/app/data`
- 程序自己管理 `data/` 目录下的子目录和文件（`master-key/master-key.json`、`bootstrap-apps.json` 等）
- 外部部署脚本（CI/生产）负责往 `data/` 目录写入需要预置的文件（如 `bootstrap-apps.json`）
- 脚本不感知 `data/` 目录下有哪些具体文件

## 目标

- `start.sh` 移除 `mkdir -p "$DATA_DIR/master-key"`
- `start.sh` 移除 `BOOTSTRAP_APPS_FILE` 变量、`BOOTSTRAP_APPS_MOUNT` 变量、文件存在性检测逻辑
- `start.sh` 将两个独立挂载合并为单一 `data/` 目录挂载：`-v "${DATA_DIR}:/app/data"`
- 程序内部自行处理 `data/` 目录下的文件读写（`master-key/master-key.json`、`bootstrap-apps.json`）
- 程序内部自行处理子目录创建（如 `master-key/` 子目录，由 KeyManager 在写入时创建）

## 遵守规则

- 严格遵守仓库 `AGENTS.md` 核心铁律：**文档先行**（改代码前必须先改文档）、**先读后改**、**代码为准**、**同步更新**
- 行为变化必须先改正式文档，再改代码
- 测试同步更新（行为变化须同步补测试）
- 日志用英文，业务域值可用中文
- 不引入新依赖
- 只改 Identity 服务

## 改动范围

### 1. 文档先行（先改）

**Identity 服务文档**（先读再改）：

- `src/services/QuantumZhou.Identity/docs/development/Deployment.md`：
  - 挂载说明从"挂载 `master-key` 子目录 + 条件挂载 `bootstrap-apps.json`"改为"挂载 `data/` 目录"
  - 说明 `data/` 目录的用途：持久化 RSA 主密钥（`master-key/master-key.json`）、读取预置应用配置（`bootstrap-apps.json`，可选）
  - 说明 `data/` 目录由部署脚本管理，启动脚本不感知目录下具体文件
  - 说明部署脚本需在启动容器前往 `data/` 目录写入 `bootstrap-apps.json`（如需预置应用）

- `src/services/QuantumZhou.Identity/docs/development/Configuration.md`：
  - RSA 主密钥章节：移除"文件 `master-key/master-key.json`"的环境变量/配置项说明中关于"启动脚本会 mkdir 子目录"的描述
  - 说明程序自行创建 `master-key/` 子目录（若不存在）

- `src/services/QuantumZhou.Identity/docs/development/LocalSetup.md`：
  - 本地开发说明：`data/` 目录由程序自动创建和管理，开发者无需手动创建子目录

- `src/services/QuantumZhou.Identity/docs/modules/Security/KeyManagement/03-DESIGN.md`：
  - KeyManager 流程说明：明确"程序检测 `data/master-key/master-key.json` 文件是否存在，不存在时自动创建 `master-key/` 子目录并生成密钥文件"

- `src/services/QuantumZhou.Identity/docs/modules/Admin/AppManagement/03-DESIGN.md`：
  - Bootstrap Apps 预置说明：明确"程序从 `data/bootstrap-apps.json` 读取预置配置，文件不存在时跳过预置"

### 2. 代码改动

#### 2.1 修改 start.sh

**修改** `src/services/QuantumZhou.Identity/start.sh`：

```bash
#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
DATA_DIR="${SCRIPT_DIR}/data"
IMAGE_NAME="quantumzhou.identity:20260502"
CONTAINER_NAME="ruoyu-identity"
NETWORK_NAME="ruoyu-net"
HTTP_PORT=5002

CONSUL_HTTP_ADDR="host.docker.internal:8500"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

DB_NAME="ruoyu_identity"
ADMIN_USERNAME="admin"
ADMIN_PASSWORD="Qwer1234"
SMS_BYPASS_CODE="666666"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"
if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker rm "$CONTAINER_NAME"
fi

# Ensure data directory exists with correct ownership for container UID 1000.
# The program manages all files/subdirectories under data/ (master-key/, bootstrap-apps.json, etc.).
# Deployment scripts write bootstrap-apps.json here before starting the container if app pre-seeding is needed.
mkdir -p "$DATA_DIR"
chown -R 1000:1000 "$DATA_DIR" 2>/dev/null || true

docker run -d \
    --name "$CONTAINER_NAME" \
    --restart unless-stopped \
    --network "$NETWORK_NAME" \
    --add-host=host.docker.internal:host-gateway \
    -p "${HTTP_PORT}:5002" \
    -e TZ=Asia/Shanghai \
    -e APP_TITLE="${CONTAINER_NAME}" \
    -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
    -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
    -e ADMIN_BOOTSTRAP_USERNAME="${ADMIN_USERNAME}" \
    -e ADMIN_BOOTSTRAP_PASSWORD="${ADMIN_PASSWORD}" \
    -e Sms__BypassCode="${SMS_BYPASS_CODE}" \
    -e Database__Name="${DB_NAME}" \
    -v "${DATA_DIR}:/app/data" \
    "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
```

**移除的内容**：
- `mkdir -p "$DATA_DIR/master-key"`（改为只 `mkdir -p "$DATA_DIR"`，子目录由程序创建）
- `BOOTSTRAP_APPS_FILE` 变量定义
- `BOOTSTRAP_APPS_MOUNT` 变量定义
- 文件存在性检测 `if [ -f "$BOOTSTRAP_APPS_FILE" ]; then ... fi` 逻辑
- `-v "${DATA_DIR}/master-key:/app/master-key"` 独立挂载
- `-v ${BOOTSTRAP_APPS_MOUNT}` 条件挂载

**新增的内容**：
- `-v "${DATA_DIR}:/app/data"` 单一目录挂载（程序在 `/app/data` 下读写所有文件）

#### 2.2 修改 KeyManager（如需要）

**读** [KeyManager.cs](src/services/QuantumZhou.Identity/backend/Host/KeyManager.cs)（或对应的主密钥管理类），确认：
- 主密钥文件路径是否从 `data/master-key/master-key.json` 改为 `data/master-key/master-key.json`（路径不变，只是确认程序自己创建子目录）
- 程序检测到 `data/master-key/` 子目录不存在时，是否自动创建

**若程序当前依赖启动脚本预先创建 `master-key/` 子目录**（例如直接 `File.WriteAllText` 而不 `Directory.CreateDirectory`），需要补充子目录创建逻辑：

```csharp
// 在 KeyManager 初始化或保存主密钥前
var keyDir = Path.GetDirectoryName(keyFilePath);
if (!string.IsNullOrEmpty(keyDir) && !Directory.Exists(keyDir))
{
    Directory.CreateDirectory(keyDir);
}
```

**若程序已自行创建子目录**：无需改动代码，只更新文档说明。

#### 2.3 修改 BootstrapApps 加载逻辑（如需要）

**读** Program.cs 中 `bootstrap-apps.json` 读取逻辑（由上一个任务实施完成），确认：
- 文件路径是 `Path.Combine(builder.Environment.ContentRootPath, "data", "bootstrap-apps.json")`
- 容器内 ContentRoot 是 `/app`，所以路径是 `/app/data/bootstrap-apps.json`——与挂载点 `/app/data` 一致，无需改动

**若路径一致**：无需改动代码。
**若路径不一致**：调整为 `Path.Combine(builder.Environment.ContentRootPath, "data", "bootstrap-apps.json")`。

#### 2.4 测试改动

**检查** `src/services/QuantumZhou.Identity/backend/Tests/` 下是否有测试依赖：
- 启动脚本创建 `master-key/` 子目录的行为
- `bootstrap-apps.json` 文件挂载路径

**若有相关测试**：更新测试逻辑，让测试自行创建临时 `data/` 目录及子目录，不依赖外部脚本。

**若 KeyManager 新增了 `Directory.CreateDirectory` 逻辑**：补充单元测试覆盖"子目录不存在时自动创建"场景。

### 3. 验证

```bash
# 在 Identity 服务目录下
cd src/services/QuantumZhou.Identity
dotnet build QuantumZhou.Identity.sln --configuration Release
dotnet test QuantumZhou.Identity.sln --configuration Release
```

所有测试通过后，运行仓库级验证：

```bash
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

**手动验证**（可选）：
1. 删除 `data/` 目录，启动 Identity，确认程序自动创建 `data/` 和 `data/master-key/` 子目录，主密钥文件生成在 `data/master-key/master-key.json`
2. 往 `data/` 目录写入 `bootstrap-apps.json`，重启 Identity，确认日志输出"Bootstrap apps file loaded"并预置应用
3. 不写入 `bootstrap-apps.json`，重启 Identity，确认日志输出"Bootstrap apps file not found"，服务正常启动

## 关键设计决策

### 为什么合并为单一 data/ 目录挂载
- **职责分离**：启动脚本只负责"提供持久化目录"，程序负责"管理目录下的文件结构"
- **减少脚本复杂度**：移除文件存在性检测、条件挂载参数构建等逻辑
- **可扩展性**：未来新增 `data/` 下的文件（如其他配置、日志、缓存），无需修改启动脚本
- **避免路径不一致**：单一挂载点消除"挂载子目录 vs 挂载单文件"的路径拼接问题

### 为什么移除 `mkdir -p master-key`
- `master-key/` 是程序内部的实现细节（主密钥文件的存放子目录），启动脚本不应该感知
- 程序（KeyManager）应该在写入文件前自行 `Directory.CreateDirectory`，这是标准的 .NET 文件 IO 实践
- 提前 `mkdir` 子目录是"防御性编程"的过度设计——程序本来就会创建，提前创建是冗余

### 为什么移除 `bootstrap-apps.json` 文件存在性检测
- 程序已经有"文件不存在则跳过预置"的容错逻辑（`if (File.Exists(...))`）
- 脚本检测文件再决定是否挂载，是重复逻辑——程序层已经处理了缺失场景
- 单一 `data/` 目录挂载后，文件存在与否由程序运行时检测，与挂载无关
- 部署脚本只需往 `data/` 目录写文件，不需要启动脚本介入

### 为什么保留 `mkdir -p "$DATA_DIR"` 和 `chown`
- `data/` 目录必须存在才能挂载到容器（否则 Docker 会创建一个空目录但 owner 是 root，容器内 UID 1000 无写权限）
- `chown -R 1000:1000` 确保容器内 UID 1000 有写权限（主密钥文件需要写入）
- 这是基础的环境准备，不属于业务逻辑

### 容器内路径与 host 路径的映射
- host 路径：`${SCRIPT_DIR}/data`（即 `start.sh` 同级的 `data/` 目录）
- 容器内路径：`/app/data`（ContentRoot 是 `/app`）
- 程序内所有相对路径（`data/master-key/master-key.json`、`data/bootstrap-apps.json`）解析为容器内 `/app/data/...`，与挂载点一致

## 风险点

1. **KeyManager 子目录创建**：若当前 KeyManager 依赖启动脚本预先创建 `master-key/` 子目录，移除 `mkdir` 后会导致主密钥文件写入失败。**必须先读 KeyManager.cs 确认**程序是否自行创建子目录，若否，需补充 `Directory.CreateDirectory` 逻辑。

2. **data 目录权限**：`chown -R 1000:1000` 是为了容器内 UID 1000 有写权限。若部署环境不支持 chown（如某些只读文件系统），需确认 Docker 已配置正确的 user namespace 或在 Dockerfile 中设置 `USER 1000`。

3. **现有 data 目录的迁移**：已部署环境中 `data/` 目录下可能已有 `master-key/` 子目录。合并挂载后，该子目录仍然存在于 `data/master-key/`，程序读取路径不变，无需迁移数据。

4. **bootstrap-apps.json 文件位置**：合并挂载后，部署脚本写入 `data/bootstrap-apps.json`（而非之前的 `data/bootstrap-apps.json`，路径不变）。若上一个任务（bootstrap-apps 机制）已实施，确认文件路径与程序读取路径一致。

5. **Dockerfile 中的 EXPOSE 和 WORKDIR**：确认 Dockerfile 的 `WORKDIR /app` 设置，确保容器内 `/app/data` 路径有效。读 [Dockerfile](src/services/QuantumZhou.Identity/backend/Host/Dockerfile) 确认。

## 执行顺序

1. 读 [start.sh](src/services/QuantumZhou.Identity/start.sh) 全文
2. 读 [KeyManager.cs](src/services/QuantumZhou.Identity/backend/Host/KeyManager.cs)（或对应主密钥管理类），确认子目录创建逻辑
3. 读 Program.cs 中 `bootstrap-apps.json` 读取逻辑，确认文件路径
4. 读 [Dockerfile](src/services/QuantumZhou.Identity/backend/Host/Dockerfile)，确认 WORKDIR
5. 用 Grep 搜索 `Tests/` 目录下所有 `master-key` / `bootstrap-apps` 引用，确认测试是否依赖启动脚本行为
6. 读所有受影响的正式文档（按上面清单）
7. **更新所有正式文档**（文档先行）
8. 若 KeyManager 需要补充 `Directory.CreateDirectory`，先改 KeyManager + 测试
9. 改 `start.sh`：移除 master-key mkdir、移除 bootstrap-apps 检测逻辑、合并为单一 data 目录挂载
10. 编译 + 单元测试
11. 运行仓库级验证脚本
12. 提交（commit message 用中文，如"refactor(identity): 简化启动脚本，统一挂载 data 目录"）

## 注意事项

- **只改 Identity 服务**，不触碰其他服务
- **不修改 KeyManager 的密钥生成逻辑**，只在必要时补充子目录创建
- **不修改 bootstrap-apps.json 的读取逻辑**（由上一个任务实施完成），只确认路径一致
- **不修改 CI 脚本生成 bootstrap-apps.json 的逻辑**（由上一个任务实施完成），只确认文件写入 `data/` 目录
- **保留 `mkdir -p "$DATA_DIR"` 和 `chown -R 1000:1000`**，这是基础环境准备
- 日志消息用英文
- 提交信息用中文
- commit 必须自包含文档 + 代码 + 测试，不能拆成多个 commit
