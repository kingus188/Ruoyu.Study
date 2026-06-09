# 可用科目列表查询 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── StudentOpenSubjectDomainService.cs  # GetAvailableSubjects
└── Service/
    └── StudentManagementGrpcServiceImpl.cs     # GetAvailableSubjects gRPC 实现
```

## 2. 实现方式

- 直接从枚举定义返回科目列表
- 无需查询数据库
- 在 protobuf 定义中使用 Subject 枚举
