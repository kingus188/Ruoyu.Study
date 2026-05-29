# Ruoyu.Study 部署文档

## 1. 环境要求

### 1.1 硬件要求

| 资源 | 最低配置 | 推荐配置 |
|------|----------|----------|
| CPU | 4 核 | 8 核 |
| 内存 | 8 GB | 16 GB |
| 磁盘空间 | 50 GB | 100 GB |
| 网络 | 100 Mbps | 1 Gbps |

### 1.2 软件依赖

| 软件 | 版本要求 |
|------|----------|
| Docker | 20.10+ |
| Docker Compose | 2.0+ |
| Linux 内核 | 5.4+ |
| 操作系统 | Ubuntu 20.04+, CentOS 8+ |

---

## 2. 部署架构图

```mermaid
graph TB
    subgraph Host["宿主机"]
        subgraph Network["Docker 网络: ruoyu-net"]
            subgraph Infra["基础设施容器"]
                PG["PostgreSQL<br/>postgres:15.17-alpine3.22"]
                RD["Redis<br/>redis:8.4.2-alpine3.22"]
                OS["SeaweedFS<br/>chrislusf/seaweedfs:4.21"]
            end

            subgraph Microservices["微服务容器"]
                ID["Identity 服务"]
                ST["Student 服务"]
                MK["Mistake 服务"]
                HW["Homework 服务"]
                QB["QuestionBank 服务"]
                VO["Vocabulary 服务"]
            end

            subgraph Portal["Portal 容器"]
                UPA["用户门户 API"]
                UPF["用户门户 前端"]
                TPA["教师门户 API"]
                TPF["教师门户 前端"]
                APA["管理门户 API"]
            end
        end
    end

    ID --> PG
    ST --> PG
    MK --> PG
    APA --> PG
    TPA --> PG

    ST --> OS
    MK --> OS
    QB --> OS

    ID --> RD

    UPA --> ID
    UPA --> ST
    UPA --> MK

    TPA --> ID
    TPA --> ST
    TPA --> MK

    APA --> ST
    APA --> MK
    APA --> ID
    APA --> TPA

    UPF --> UPA
    TPF --> TPA
```

---

## 3. Docker 部署指南

### 3.1 目录结构说明

`scripts/` 目录按功能模块组织，每个模块包含构建和部署脚本：

```
scripts/
├── 1.env/                    # 基础设施
│   ├── start-postgres.sh
│   ├── start-redis.sh
│   └── start-seaweedfs.sh
├── 2.identity/               # Identity 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 3.student/                # Student 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 4.homework/               # Homework 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 5.mistake/                # Mistake 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 6.questionbank/           # QuestionBank 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 7.vocabulary/             # Vocabulary 服务
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
├── 8.teacher-portal/         # 教师门户
│   ├── 1.build.api/
│   │   ├── Dockerfile
│   │   └── build.sh
│   ├── 2.build.web/
│   │   ├── Dockerfile
│   │   ├── build.sh
│   │   └── nginx.conf
│   ├── 3.deploy.api/
│   │   └── start.sh
│   └── 4.deploy.web/
│       └── start.sh
├── 9.admin-portal/           # 管理门户
│   ├── 1.build/
│   │   ├── Dockerfile
│   │   └── build.sh
│   └── 2.deploy/
│       └── start.sh
└── 10.user-portal/           # 用户门户
    ├── 1.build.api/
    │   ├── Dockerfile
    │   └── build.sh
    ├── 2.build.web/
    │   ├── Dockerfile
    │   ├── build.sh
    │   └── nginx.conf
    ├── 3.deploy.api/
    │   └── start.sh
    └── 4.deploy.web/
        └── start.sh
```

### 3.2 部署步骤

#### 步骤 1: 克隆项目

```bash
git clone <repository-url>
cd Ruoyu.Study
```

#### 步骤 2: 启动基础设施

按顺序启动基础设施服务：

```bash
# 启动 PostgreSQL
cd scripts/1.env
./start-postgres.sh

# 启动 Redis
./start-redis.sh

# 启动 SeaweedFS
./start-seaweedfs.sh
```

#### 步骤 3: 构建微服务镜像

```bash
# 构建 Identity 服务
cd scripts/2.identity/1.build
./build.sh

# 构建 Student 服务
cd ../../3.student/1.build
./build.sh

# 构建 Mistake 服务
cd ../../5.mistake/1.build
./build.sh

# 构建 Homework 服务
cd ../../4.homework/1.build
./build.sh

# 构建 QuestionBank 服务
cd ../../6.questionbank/1.build
./build.sh

# 构建 Vocabulary 服务
cd ../../7.vocabulary/1.build
./build.sh
```

#### 步骤 4: 构建 Portal 镜像

```bash
# 构建教师门户 API 和前端
cd scripts/8.teacher-portal/1.build.api
./build.sh
cd ../2.build.web
./build.sh

# 构建管理门户
cd ../../9.admin-portal/1.build
./build.sh

# 构建用户门户 API 和前端
cd ../../10.user-portal/1.build.api
./build.sh
cd ../2.build.web
./build.sh
```

#### 步骤 5: 部署微服务

```bash
# 部署 Identity 服务
cd scripts/2.identity/2.deploy
./start.sh

# 部署 Student 服务
cd ../../3.student/2.deploy
./start.sh

# 部署 Mistake 服务
cd ../../5.mistake/2.deploy
./start.sh

# 部署 Homework 服务
cd ../../4.homework/2.deploy
./start.sh

# 部署 QuestionBank 服务
cd ../../6.questionbank/2.deploy
./start.sh

# 部署 Vocabulary 服务
cd ../../7.vocabulary/2.deploy
./start.sh
```

#### 步骤 6: 部署 Portal

```bash
# 部署教师门户 API 和前端
cd scripts/8.teacher-portal/3.deploy.api
./start.sh
cd ../4.deploy.web
./start.sh

# 部署管理门户
cd ../../9.admin-portal/2.deploy
./start.sh

# 部署用户门户 API 和前端
cd ../../10.user-portal/3.deploy.api
./start.sh
cd ../4.deploy.web
./start.sh
```

---

## 4. 配置项说明

### 4.1 数据库配置 (PostgreSQL)

**配置文件位置：** 各服务的 `appsettings.json`

**连接字符串格式：**
```json
{
  "ConnectionStrings": {
    "Default": "Host=ruoyu-postgres;Port=5432;Database=<db-name>;Username=postgres;Password=postgres"
  }
}
```

**数据库列表：**

| 数据库名称 | 所属服务 | 说明 |
|------------|----------|------|
| `quantumzhou_identity` | Identity 服务 | 用户认证数据 |
| `ruoyu_study_student` | Student 服务 | 学生档案与上传记录 |
| `ruoyu_study_mistake` | Mistake 服务 | 错题数据 |
| `ruoyu_study_admin` | Admin Portal | 审计日志 |
| `ruoyu_teacher` | Teacher Portal | 教师账户数据 |

### 4.2 Redis 配置

**配置文件位置：** Identity 服务 `appsettings.json`

**默认参数：**
- 容器名: `ruoyu-redis`
- 密码: `redis123`
- 网络: `ruoyu-net`

### 4.3 对象存储配置 (SeaweedFS)

**配置文件位置：** 各服务的 `appsettings.json`

```json
{
  "Oss": {
    "Endpoint": "ruoyu-seaweedfs:8333",
    "AccessKey": "seaweedfs_admin",
    "SecretKey": "seaweedfs_admin",
    "BucketName": "ruoyu-study"
  }
}
```

**默认参数：**
- 容器名: `ruoyu-seaweedfs`
- 网络: `ruoyu-net`
- S3 端口: 8333
- Master 端口: 9333
- Filer 端口: 8888

### 4.4 Identity 服务配置

**配置文件：** `backend/QuantumZhou.Identity/backend/Host/appsettings.json`

```json
{
  "Endpoints": {
    "Grpc": 5001,
    "Http": 5002,
    "AdminApi": 5010
  },
  "Jwt": {
    "Issuer": "QuantumZhou.Identity",
    "Audience": "QuantumZhou.microservices",
    "TokenExpirationHours": 2
  },
  "RefreshToken": {
    "ExpirationDays": 7
  },
  "AdminBootstrap": {
    "Username": "admin",
    "Password": "Admin@2026"
  }
}
```

### 4.5 Student 服务配置

**配置文件：** `backend/ruoyu.student/src/Host/appsettings.json`

```json
{
  "HomeworkService": {
    "Address": "http://ruoyu-homework:5008"
  },
  "MistakeService": {
    "Address": "http://ruoyu-mistake:5006"
  },
  "VlAnalyzer": {
    "ApiKey": "<your-api-key>",
    "ApiBaseUrl": "https://api.siliconflow.cn/v1",
    "Model": "Qwen/Qwen3-VL-30B-A3B-Instruct",
    "MaxTokens": 1024,
    "Temperature": 0.1,
    "MaxImagesPerRequest": 5,
    "RequestTimeoutSeconds": 60,
    "MaxRetries": 2,
    "RetryDelayMs": 1000
  },
  "FingerprintCleanup": {
    "IntervalHours": 6,
    "CompletedRetentionDays": 30,
    "FailedRetentionDays": 7,
    "ReturnedRetentionDays": 30,
    "StalePendingRetentionDays": 7,
    "BatchSize": 500
  }
}
```

### 4.6 用户门户配置

**配置文件：** `user_portal/backend/appsettings.json`

```json
{
  "IdentityService": {
    "GrpcUrl": "http://ruoyu-identity:5001",
    "Authority": "http://ruoyu-identity:5002"
  },
  "StudentService": {
    "GrpcUrl": "http://ruoyu-student:5005"
  },
  "MistakeService": {
    "GrpcUrl": "http://ruoyu-mistake:5006"
  },
  "TeacherPortal": {
    "InternalUrl": "http://ruoyu-teacher-portal-api:5004",
    "AdminApiKey": "",
    "SsoPath": "/api/auth/sso"
  }
}
```

---

## 5. 健康检查与验证步骤

### 5.1 容器状态检查

```bash
# 查看所有运行中的容器
docker ps --filter "network=ruoyu-net"

# 查看容器日志
docker logs -f <container-name>

# 查看容器资源使用情况
docker stats
```

### 5.2 基础设施健康检查

#### PostgreSQL 健康检查

```bash
# 进入 PostgreSQL 容器
docker exec -it ruoyu-postgres psql -U postgres

# 列出所有数据库
\l

# 退出
\q
```

#### Redis 健康检查

```bash
# 进入 Redis 容器
docker exec -it ruoyu-redis redis-cli -a redis123

# Ping Redis
PING

# 退出
exit
```

#### SeaweedFS 健康检查

访问 SeaweedFS Web UI: `http://<host-ip>:9333`

### 5.3 服务健康检查

#### Identity 服务

```bash
# 检查 gRPC 端口
nc -zv <host-ip> 5001

# 检查 HTTP 端口
curl http://<host-ip>:5002/health
```

#### Student 服务

```bash
# 检查 gRPC 端口
nc -zv <host-ip> 5005
```

#### Mistake 服务

```bash
# 检查 gRPC 端口
nc -zv <host-ip> 5006
```

#### 教师门户 API

```bash
# 检查 HTTP 端口
curl http://<host-ip>:5004/health
```

#### 管理门户 API

```bash
# 检查 HTTP 端口
curl http://<host-ip>:5020/health
```

### 5.4 前端访问验证

| 门户 | 访问地址 |
|------|----------|
| 用户门户前端 | `http://<host-ip>:5173` |
| 教师门户前端 | `http://<host-ip>:5174` |
| 管理门户前端 | `http://<host-ip>:5175` |

### 5.5 完整验证流程

1. **访问用户门户前端**，确认页面正常加载
2. **尝试注册/登录**，验证 Identity 服务正常工作
3. **上传一张错题图片**，验证文件上传和对象存储正常
4. **等待 VL 分析完成**，验证 Student 服务和 VL API 集成正常
5. **登录教师门户**，验证错题审核流程正常
6. **登录管理门户**，验证审计功能正常

---

## 6. 端口映射汇总

| 端口 | 服务 | 协议 | 说明 |
|------|------|------|------|
| 5001 | Identity | gRPC | 内部服务认证 |
| 5002 | Identity | HTTP | 对外认证 API |
| 5004 | Teacher Portal API | HTTP | 教师门户后端 |
| 5005 | Student | gRPC | 学生服务 |
| 5006 | Mistake | gRPC | 错题服务 |
| 5008 | Homework | gRPC | 作业服务 |
| 5009 | Homework | HTTP | 作业服务 HTTP |
| 5010 | Identity Admin API | HTTP | 身份管理 API |
| 5020 | Admin Portal API | HTTP | 管理门户后端 |
| 5173 | 用户门户前端 | HTTP | 用户门户 |
| 5174 | 教师门户前端 | HTTP | 教师门户 |
| 5175 | 管理门户前端 | HTTP | 管理门户 |
| 5432 | PostgreSQL | TCP | 数据库 |
| 6379 | Redis | TCP | 缓存 |
| 8333 | SeaweedFS S3 | HTTP | 对象存储 |
| 9333 | SeaweedFS Master | HTTP | SeaweedFS 管理界面 |
| 20100 | Vocabulary | HTTP | 词汇服务 |

---

## 7. 常见问题排查

### 7.1 容器无法启动

```bash
# 查看容器日志
docker logs <container-name>

# 检查网络是否存在
docker network ls | grep ruoyu-net

# 检查端口是否被占用
netstat -tuln | grep <port>
```

### 7.2 服务间通信失败

- 确认所有容器在同一 `ruoyu-net` 网络中
- 使用容器名而非 localhost 进行通信
- 检查防火墙规则

### 7.3 数据库连接失败

- 确认 PostgreSQL 容器正在运行
- 验证连接字符串中的主机名、端口、用户名和密码
- 检查数据库是否已创建

### 7.4 VL 分析失败

- 确认 `VlAnalyzer:ApiKey` 已正确配置
- 检查网络是否能访问 `https://api.siliconflow.cn`
- 查看 Student 服务日志获取详细错误信息
