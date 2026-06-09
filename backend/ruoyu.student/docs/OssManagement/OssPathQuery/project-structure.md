# 已注册 OSS 路径查询 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Database/
│   └── Repositories/
│       └── ImageFingerprintRepository.cs  # oss_path 查询
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # GetRegisteredOssPaths gRPC 实现
```

## 2. 数据库索引

- `idx_image_fingerprint_oss_path` ON (oss_path)
