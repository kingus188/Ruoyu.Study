# OSS 对象删除 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── OssDomainService.cs   # 删除业务逻辑
├── Database/
│   └── Repositories/
│       └── ImageFingerprintRepository.cs  # 指纹清理
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # DeleteOssObject gRPC 实现
```

## 2. 执行流程

1. `_fingerprintRepository.RemoveByOssPathAsync(objectPath)`
2. `_unitOfWork.SaveChangesAsync()`
3. `_ossService.DeleteAsync(objectPath)`
