# 学生档案更新 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── StudentProfileDomainService.cs  # UpdateStudentAsync
├── Database/
│   └── Repositories/
│       └── StudentProfileRepository.cs
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # UpdateStudent gRPC 实现
```

## 2. 乐观锁

使用 updated_at 时间戳检查并发冲突。
