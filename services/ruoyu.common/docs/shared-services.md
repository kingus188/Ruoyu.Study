# 共享服务

## S3OssService

路径：`Oss/S3OssService.cs`

S3 兼容的对象存储服务，用于上传/下载/删除文件。底层对接 SeaweedFS。

### 桶（Bucket）枚举

| OssBucket 值 | 路径前缀 |
|--------------|----------|
| Mistakes | mistakes |
| Uploads | uploads |
| Questions | questions |

### 配置示例（各服务 appsettings.json）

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

## DatabaseInitializer

路径：`Database/DatabaseInitializer.cs`

数据库自动迁移与初始化工具。各服务在启动时调用以确保数据库结构最新。

主要功能：
- 自动检测并应用待执行的 EF Core 迁移
- 兼容遗留数据库（由 EnsureCreated 创建）迁移到 Migrations 模式
- 支持缺失表自动修复（需提供建表 SQL 回调）
- 同时支持 PostgreSQL 和 SQLite
