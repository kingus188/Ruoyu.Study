# OSS 对象列表查询 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Common/
│   └── Oss/
│       ├── IOssService.cs          # OSS 服务接口
│       ├── S3OssService.cs         # S3 兼容存储实现
│       └── LocalFileOssService.cs  # 本地文件存储（开发/测试）
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # ListOssObjects gRPC 实现
```

## 2. 依赖注入

| 服务 | 生命周期 | 说明 |
|------|----------|------|
| IOssService | Singleton | OSS 服务 |

## 3. 配置

| 配置项 | 说明 |
|--------|------|
| `Oss:Endpoint` | OSS 服务端点 |
| `Oss:AccessKey` | OSS 访问密钥 |
| `Oss:SecretKey` | OSS 密钥 |
| `Oss:BucketName` | 默认存储桶名称 |
| `USE_LOCAL_OSS` | 环境变量，设为 "1" 使用本地文件存储 |
| `OSS_LOCAL_PATH` | 本地存储路径（默认 "data/oss"） |
