# Ruoyu.Study 运维文档

## 1. 日志规范

### 1.1 日志级别

项目使用标准的 Microsoft.Extensions.Logging 日志级别：

| 级别 | 用途 | 示例场景 |
|------|------|----------|
| Trace | 最详细的调试信息，包含敏感数据 | 详细的请求/响应内容 |
| Debug | 调试信息，用于开发阶段 | 方法调用流程、变量值 |
| **Information** | **一般信息，记录应用程序流程** | **服务启动、关键操作完成** |
| **Warning** | **警告信息，非关键性错误** | **外部服务连接失败、重试操作** |
| **Error** | **错误信息，记录异常和失败** | **数据库操作失败、API 调用异常** |
| Critical | 严重错误，导致应用程序崩溃 | 系统级故障、数据损坏 |

### 1.2 日志格式

Identity 服务使用 JSON 格式日志，配置如下：

```json
{
  "Logging": {
    "Console": {
      "FormatterName": "json",
      "FormatterOptions": {
        "SingleLine": true,
        "IncludeScopes": true,
        "TimestampFormat": "yyyy-MM-ddTHH:mm:ss.fffZ"
      }
    }
  }
}
```

日志条目包含以下字段：
- `Timestamp`: 时间戳（ISO 8601 格式）
- `LogLevel`: 日志级别
- `Category`: 日志分类（通常为类名）
- `Message`: 日志消息
- `Exception`: 异常信息（如适用）
- `Scopes`: 作用域信息（如请求 ID、用户 ID）

### 1.3 日志存储位置

| 环境 | 存储方式 | 位置 |
|------|----------|------|
| 开发环境 | 控制台输出 | 标准输出/标准错误 |
| 生产环境 | Docker 日志 | `docker logs <container-name>` |

建议配置日志轮转以避免磁盘空间耗尽。

### 1.4 日志查询示例

```bash
# 查看 Identity 服务实时日志
docker logs -f ruoyu-identity

# 查看 Student 服务最近 100 条日志
docker logs --tail 100 ruoyu-student

# 查看包含错误的日志
docker logs ruoyu-identity 2>&1 | grep -i error

# 按时间范围查询日志
docker logs ruoyu-identity --since 2024-01-01T00:00:00 --until 2024-01-02T00:00:00
```

### 1.5 日志最佳实践

1. **结构化日志**：使用参数化日志而非字符串拼接
   ```csharp
   // ✅ 推荐
   _logger.LogInformation("User {UserId} logged in at {Time}", userId, DateTime.Now);
   
   // ❌ 避免
   _logger.LogInformation($"User {userId} logged in at {DateTime.Now}");
   ```

2. **敏感信息**：不要记录密码、令牌、个人身份信息等敏感数据

3. **日志级别控制**：生产环境默认使用 Information 级别，可通过配置调整

4. **相关性 ID**：使用 CorrelationId 关联同一个请求的所有日志

---

## 2. 监控指标

### 2.1 Prometheus 指标

Identity 服务集成了 OpenTelemetry 和 Prometheus：

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation()
               .AddRuntimeInstrumentation()
               .AddPrometheusExporter();
    })
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation()
               .AddHttpClientInstrumentation()
               .AddSource("QuantumZhou.Identity");
    });
```

Prometheus 端点：`http://<host>:5002/metrics`

### 2.2 关键监控指标

| 指标类别 | 指标名称 | 说明 | 采集来源 |
|----------|----------|------|----------|
| 系统资源 | CPU 使用率 | 容器 CPU 使用百分比 | Docker Stats / Prometheus |
| 系统资源 | 内存使用率 | 容器内存使用百分比 | Docker Stats / Prometheus |
| 系统资源 | 磁盘使用率 | 数据目录磁盘使用百分比 | 磁盘监控 |
| 服务性能 | 请求延迟 | API 请求响应时间分布 | Prometheus Histogram |
| 服务性能 | 请求速率 | 每秒请求数 (RPS) | Prometheus Counter |
| 服务性能 | 错误率 | 失败请求占比 | Prometheus Counter |
| 数据库 | 连接池使用 | 数据库连接池利用率 | EF Core / Prometheus |
| 数据库 | 查询延迟 | 数据库查询响应时间 | EF Core / Prometheus |
| 业务指标 | 登录次数 | 每日/每小时登录次数 | 应用自定义指标 |
| 业务指标 | 注册用户数 | 新增用户数量 | 应用自定义指标 |
| 业务指标 | 错题上传数 | 错题图片上传数量 | 应用自定义指标 |

### 2.3 告警阈值

| 指标 | 警告阈值 | 严重阈值 | 建议响应时间 |
|------|----------|----------|--------------|
| CPU 使用率 | > 70% 持续 5 分钟 | > 90% 持续 2 分钟 | 30 分钟 / 立即 |
| 内存使用率 | > 75% 持续 5 分钟 | > 90% 持续 2 分钟 | 30 分钟 / 立即 |
| 磁盘使用率 | > 80% | > 90% | 2 小时 / 30 分钟 |
| 请求延迟（P95）| > 500ms | > 2s | 30 分钟 / 立即 |
| 错误率 | > 5% | > 20% | 30 分钟 / 立即 |
| 数据库连接池 | > 80% 利用率 | > 95% 利用率 | 1 小时 / 立即 |
| 服务健康检查 | 连续 3 次失败 | 连续 5 次失败 | 5 分钟 / 立即 |

---

## 3. 健康检查机制

### 3.1 健康检查端点

| 服务 | 健康检查端点 | 端口 | 说明 |
|------|--------------|------|------|
| Identity | `/health` | 5002 | HTTP 端点，包含数据库检查 |
| Student | gRPC Health Check | 5005 | gRPC 健康检查服务，包含数据库检查 |
| QuestionBank | `/health` | - | HTTP 端点 |
| Teacher Portal API | `/health` | 5004 | HTTP 端点 |
| Admin Portal API | `/health` | 5020 | HTTP 端点 |

### 3.2 健康检查实现示例

**Identity 服务 (Program.cs:542-552)**:
```csharp
builder.Services.AddHealthChecks()
    .AddDbContextCheck<IdentityDbContext>("database");

// ...

app.MapHealthChecks("/health");
```

**Student 服务 (Program.cs:101-121)**:
```csharp
builder.Services.AddGrpcHealthChecks();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudentDbContext>("studentdb");

// ...

app.MapGrpcHealthChecksService();
```

### 3.3 手动健康检查命令

```bash
# Identity 服务
curl http://localhost:5002/health

# Teacher Portal API
curl http://localhost:5004/health

# Admin Portal API
curl http://localhost:5020/health

# 使用 grpc_health_probe 检查 gRPC 服务
grpc_health_probe -addr=localhost:5005
```

### 3.4 健康检查响应

健康检查返回 HTTP 状态码：
- `200 OK`: 服务健康
- `503 Service Unavailable`: 服务不健康

### 3.5 Kubernetes 健康检查配置示例

```yaml
livenessProbe:
  httpGet:
    path: /health
    port: 5002
  initialDelaySeconds: 30
  periodSeconds: 10
  timeoutSeconds: 5
  failureThreshold: 3

readinessProbe:
  httpGet:
    path: /health
    port: 5002
  initialDelaySeconds: 10
  periodSeconds: 5
  timeoutSeconds: 3
  failureThreshold: 1
```

---

## 4. 备份与恢复策略

### 4.1 数据库备份

#### PostgreSQL 备份

```bash
# 备份单个数据库
docker exec ruoyu-postgres pg_dump -U postgres quantumzhou_identity > backup_identity_$(date +%Y%m%d_%H%M%S).sql
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student > backup_student_$(date +%Y%m%d_%H%M%S).sql
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_mistake > backup_mistake_$(date +%Y%m%d_%H%M%S).sql

# 备份所有数据库
docker exec ruoyu-postgres pg_dumpall -U postgres > backup_all_$(date +%Y%m%d_%H%M%S).sql

# 压缩备份
gzip backup_identity_$(date +%Y%m%d_%H%M%S).sql
```

#### 自动化备份脚本

创建 `backup-databases.sh`:

```bash
#!/bin/bash
BACKUP_DIR="/path/to/backups"
DATE=$(date +%Y%m%d_%H%M%S)
RETENTION_DAYS=30

mkdir -p $BACKUP_DIR

# 备份各数据库
docker exec ruoyu-postgres pg_dump -U postgres quantumzhou_identity | gzip > $BACKUP_DIR/identity_$DATE.sql.gz
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student | gzip > $BACKUP_DIR/student_$DATE.sql.gz
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_mistake | gzip > $BACKUP_DIR/mistake_$DATE.sql.gz

# 删除旧备份
find $BACKUP_DIR -name "*.sql.gz" -mtime +$RETENTION_DAYS -delete

echo "Backup completed: $DATE"
```

添加到 crontab（每天凌晨 2 点执行）：
```bash
0 2 * * * /path/to/backup-databases.sh >> /var/log/ruoyu-backup.log 2>&1
```

### 4.2 对象存储备份 (SeaweedFS)

```bash
# 备份 SeaweedFS 数据卷
docker stop ruoyu-seaweedfs
tar -czf seaweedfs_backup_$(date +%Y%m%d_%H%M%S).tar.gz /path/to/seaweedfs/data
docker start ruoyu-seaweedfs
```

或者使用 SeaweedFS 内置的备份功能：
```bash
# 导出 bucket 数据
docker exec ruoyu-seaweedfs weed shell -filer="localhost:8888" -s3 -command="fs.copy /buckets/ruoyu-study /backup/ruoyu-study-$(date +%Y%m%d)"
```

### 4.3 数据库恢复

```bash
# 停止相关服务
docker stop ruoyu-identity ruoyu-student ruoyu-mistake

# 恢复单个数据库
gunzip -c backup_identity_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d quantumzhou_identity

# 如果数据库不存在，先创建
docker exec -i ruoyu-postgres psql -U postgres -c "CREATE DATABASE quantumzhou_identity;"
gunzip -c backup_identity_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d quantumzhou_identity

# 重启服务
docker start ruoyu-identity ruoyu-student ruoyu-mistake
```

### 4.4 备份验证

定期验证备份的完整性：

```bash
# 恢复到临时数据库验证
docker exec -i ruoyu-postgres psql -U postgres -c "CREATE DATABASE verify_identity;"
gunzip -c backup_identity_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d verify_identity
docker exec -i ruoyu-postgres psql -U postgres -d verify_identity -c "SELECT COUNT(*) FROM accounts;"
docker exec -i ruoyu-postgres psql -U postgres -c "DROP DATABASE verify_identity;"
```

### 4.5 备份存储策略

| 备份类型 | 频率 | 保留期 | 存储位置 |
|----------|------|--------|----------|
| 完整数据库备份 | 每日 | 30 天 | 本地 + 异地 |
| 增量备份（如适用）| 每小时 | 7 天 | 本地 |
| 对象存储备份 | 每周 | 90 天 | 本地 + 异地 |
| 配置文件备份 | 每次变更 | 永久 | 版本控制系统 |

---

## 5. 常见问题排查手册

### 5.1 服务启动失败

**症状**：容器无法启动或立即退出

**排查步骤**：
```bash
# 1. 查看容器日志
docker logs <container-name>

# 2. 检查端口占用
netstat -tuln | grep <port>
# 或
lsof -i :<port>

# 3. 检查 Docker 网络
docker network ls | grep ruoyu-net
docker inspect ruoyu-net

# 4. 检查依赖服务是否运行
docker ps | grep -E "postgres|redis|seaweedfs"

# 5. 检查配置文件
docker exec <container-name> cat /app/appsettings.json
```

**常见原因**：
- 数据库连接失败：检查连接字符串、数据库是否运行
- 端口冲突：修改端口映射或停止占用端口的进程
- 配置错误：检查 appsettings.json 中的配置项
- 资源不足：检查主机内存和磁盘空间

### 5.2 数据库连接失败

**症状**：日志中显示数据库连接错误

**排查步骤**：
```bash
# 1. 检查 PostgreSQL 容器状态
docker ps | grep postgres

# 2. 测试数据库连接
docker exec -it ruoyu-postgres psql -U postgres -d quantumzhou_identity

# 3. 检查数据库是否存在
docker exec -i ruoyu-postgres psql -U postgres -c "\l"

# 4. 检查网络连通性
docker exec <app-container> ping ruoyu-postgres

# 5. 验证连接字符串
# 查看服务配置中的 ConnectionStrings
```

**常见原因**：
- PostgreSQL 容器未启动
- 数据库不存在
- 用户名/密码错误
- 网络隔离问题
- 连接池耗尽

### 5.3 gRPC 服务调用失败

**症状**：服务间 gRPC 调用超时或失败

**排查步骤**：
```bash
# 1. 检查目标服务是否运行
docker ps | grep <service-name>

# 2. 检查端口监听
docker exec <app-container> netstat -tuln | grep <grpc-port>

# 3. 使用 grpcurl 测试
grpcurl -plaintext <host>:<port> list

# 4. 检查网络连接
docker exec <source-container> ping <target-container>

# 5. 查看服务日志
docker logs <target-service-container>
```

**常见原因**：
- 目标服务未启动
- 网络不通（容器不在同一网络）
- gRPC 端口配置错误
- TLS/SSL 配置问题
- 请求/响应消息过大

### 5.4 文件上传失败

**症状**：用户无法上传错题图片

**排查步骤**：
```bash
# 1. 检查 SeaweedFS 状态
docker ps | grep seaweedfs
curl http://localhost:9333

# 2. 检查 OSS 配置
# 查看服务 appsettings.json 中的 Oss 配置

# 3. 测试 OSS 连接
# 查看服务启动日志中的 MinIO 连接检查

# 4. 检查磁盘空间
df -h /path/to/seaweedfs/data

# 5. 检查 Student 服务日志
docker logs ruoyu-student | grep -i oss
```

**常见原因**：
- SeaweedFS 服务未运行
- OSS 配置错误（Endpoint、AccessKey、SecretKey）
- Bucket 不存在
- 磁盘空间不足
- 权限问题

### 5.5 VL 分析失败

**症状**：错题图片上传后分析失败或超时

**排查步骤**：
```bash
# 1. 检查 VlAnalyzer 配置
docker exec ruoyu-student cat /app/appsettings.json | grep -A 10 VlAnalyzer

# 2. 检查 API Key 是否配置
# 确认 VlAnalyzer:ApiKey 不为空

# 3. 测试外部 API 连通性
docker exec ruoyu-student curl -I https://api.siliconflow.cn

# 4. 查看 Student 服务日志
docker logs ruoyu-student | grep -i "VL analysis"

# 5. 检查上传记录状态
# 查询数据库中的 image_upload_records 表
```

**常见原因**：
- API Key 未配置或无效
- 网络无法访问外部 API
- API 请求超时
- 图片格式不支持
- VL 分析服务异常

### 5.6 身份认证失败

**症状**：用户无法登录或 JWT 验证失败

**排查步骤**：
```bash
# 1. 检查 Identity 服务状态
curl http://localhost:5002/health

# 2. 查看 Identity 服务日志
docker logs ruoyu-identity | grep -i error

# 3. 检查 KeyManager 初始化
docker logs ruoyu-identity | grep "KeyManager initialization"

# 4. 验证 JWKS 端点
curl http://localhost:5002/.well-known/jwks

# 5. 检查 JWT 配置
# 确认各服务中的 JWT Issuer 和 Audience 配置一致
```

**常见原因**：
- Identity 服务未运行
- KeyManager 初始化失败
- JWT 配置不匹配
- 令牌过期
- 用户被禁用

### 5.7 性能问题排查

**症状**：系统响应慢或超时

**排查步骤**：
```bash
# 1. 检查容器资源使用
docker stats

# 2. 查看慢查询日志（PostgreSQL）
docker exec ruoyu-postgres psql -U postgres -c "SELECT * FROM pg_stat_statements ORDER BY mean_exec_time DESC LIMIT 10;"

# 3. 检查数据库连接池
# 查看应用日志中的连接池相关信息

# 4. 分析 Prometheus 指标
# 查看 /metrics 端点或 Grafana 仪表盘

# 5. 生成应用性能分析（如适用）
# dotnet-trace、dotnet-dump 等工具
```

**常见原因**：
- CPU/内存资源不足
- 数据库慢查询
- 连接池耗尽
- 外部服务响应慢
- 缓存未命中

---

## 6. 扩容与升级策略

### 6.1 服务扩容

#### 垂直扩容（增加单实例资源）

```bash
# 修改容器资源限制
docker update --cpus 4 --memory 8g ruoyu-identity

# 或在 docker run 时指定
docker run -d --name ruoyu-identity --cpus 4 --memory 8g ...
```

#### 水平扩容（增加实例数量）

对于无状态服务，可以部署多个实例并通过负载均衡分发请求：

```yaml
# docker-compose.yml 示例
version: '3.8'
services:
  identity:
    image: ruoyu-identity:latest
    deploy:
      replicas: 3
    networks:
      - ruoyu-net
  
  identity-lb:
    image: nginx:alpine
    ports:
      - "5001:5001"
      - "5002:5002"
    volumes:
      - ./nginx.conf:/etc/nginx/nginx.conf
    networks:
      - ruoyu-net
```

### 6.2 数据库扩容

#### PostgreSQL 主从复制

1. 配置主服务器
2. 配置从服务器
3. 设置流式复制
4. 配置读写分离

#### 分库分表

当单库数据量过大时，考虑按业务模块或用户 ID 进行分库分表。

### 6.3 升级流程

#### 零停机升级（蓝绿部署）

```bash
# 1. 部署新版本（绿色环境）
docker run -d --name ruoyu-identity-v2 --network ruoyu-net ruoyu-identity:v2

# 2. 验证新版本健康
curl http://ruoyu-identity-v2:5002/health

# 3. 更新负载均衡配置，切换流量到新版本

# 4. 停止旧版本（蓝色环境）
docker stop ruoyu-identity-v1
docker rm ruoyu-identity-v1
```

#### 滚动升级

```bash
# 使用 Docker Compose 滚动更新
docker-compose up -d --no-deps --scale identity=2 identity

# 等待新实例健康
sleep 30

# 缩减旧实例
docker-compose up -d --no-deps --scale identity=1 identity
```

### 6.4 数据库迁移

项目使用 EF Core 迁移：

```bash
# 生成迁移（开发环境）
cd backend/QuantumZhou.Identity/backend/Database
dotnet ef migrations add <MigrationName>

# 应用迁移（生产环境建议手动执行）
# 方法 1：应用启动时自动迁移（配置 Database:AutoMigrate=true）
# 方法 2：手动执行迁移脚本

# 查看待应用的迁移
docker exec ruoyu-identity dotnet ef migrations list --project /app/Database

# 应用迁移
docker exec ruoyu-identity dotnet ef database update --project /app/Database
```

**升级前检查清单**：
- [ ] 备份所有数据库
- [ ] 在测试环境验证迁移脚本
- [ ] 准备回滚方案
- [ ] 通知用户维护时间窗口
- [ ] 监控升级过程和服务健康状态

### 6.5 回滚流程

当升级出现问题时，按以下步骤回滚：

```bash
# 1. 停止新版本容器
docker stop ruoyu-identity-v2

# 2. 恢复数据库（如需要）
gunzip -c backup_before_upgrade.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d quantumzhou_identity

# 3. 启动旧版本容器
docker start ruoyu-identity-v1

# 4. 验证服务健康
curl http://localhost:5002/health

# 5. 检查业务功能正常
```

### 6.6 配置变更管理

1. 使用版本控制管理配置文件
2. 不同环境（开发/测试/生产）使用不同配置
3. 敏感配置（密码、密钥）使用环境变量或密钥管理服务
4. 配置变更后需要重启服务才能生效

```bash
# 使用环境变量覆盖配置
docker run -d \
  --name ruoyu-identity \
  -e ConnectionStrings__PostgreSQL="Host=ruoyu-postgres;Port=5432;Database=quantumzhou_identity;Username=postgres;Password=${DB_PASSWORD}" \
  --network ruoyu-net \
  ruoyu-identity:latest
```

---

## 7. 附录

### 7.1 服务端口汇总

| 端口 | 服务 | 协议 | 说明 |
|------|------|------|------|
| 5001 | Identity | gRPC | 内部服务认证 |
| 5002 | Identity | HTTP | 对外认证 API + 健康检查 + Metrics |
| 5004 | Teacher Portal API | HTTP | 教师门户后端 + 健康检查 |
| 5005 | Student | gRPC | 学生服务 + gRPC 健康检查 |
| 5006 | Mistake | gRPC | 错题服务 |
| 5007 | Mistake | HTTP | 错题服务 HTTP |
| 5008 | Homework | gRPC | 作业服务 |
| 5009 | Homework | HTTP | 作业服务 HTTP |
| 5020 | Admin Portal API | HTTP | 管理门户后端 + 健康检查 |
| 5432 | PostgreSQL | TCP | 数据库 |
| 6379 | Redis | TCP | 缓存 |
| 8333 | SeaweedFS S3 | HTTP | 对象存储 |
| 9333 | SeaweedFS Master | HTTP | SeaweedFS 管理界面 |

### 7.2 常用运维命令

```bash
# 查看所有服务状态
docker ps --filter "network=ruoyu-net"

# 查看所有服务日志（按时间顺序）
docker compose logs -f --tail=100

# 重启所有服务
docker compose restart

# 进入容器调试
docker exec -it <container-name> /bin/sh

# 查看容器资源使用
docker stats

# 清理未使用的 Docker 资源
docker system prune -a
```

### 7.3 联系支持

- 问题反馈：[GitHub Issues](https://github.com/your-org/Ruoyu.Study/issues)
- 技术支持：support@ruoyu.study
- 紧急联系人：oncall@ruoyu.study (24/7)
