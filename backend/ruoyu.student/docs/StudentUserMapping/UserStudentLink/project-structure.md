# 用户学生关联 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   └── StudentUserMappingModel.cs
│   ├── Repositories/
│   │   └── IStudentUserMappingRepository.cs
│   └── Services/
│       └── StudentUserMappingDomainService.cs
├── Database/
│   ├── Entities/
│   │   └── StudentUserMappingEntity.cs
│   └── Repositories/
│       └── StudentUserMappingRepository.cs
└── Service/
    └── StudentManagementGrpcServiceImpl.cs
```

## 2. gRPC 接口

| 方法 | 说明 |
|------|------|
| LinkIdentityAccountToStudent | 关联用户到学生 |
| UnlinkIdentityAccountFromStudent | 解除用户与学生的关联 |
| GetIdentityAccountsByStudentId | 查询学生的关联用户列表 |
| GetStudentsByIdentityAccountId | 查询用户下的学生列表 |
