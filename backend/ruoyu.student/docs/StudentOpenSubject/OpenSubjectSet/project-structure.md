# 学生开放科目设置 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── StudentOpenSubjectDomainService.cs  # SetOpenSubjectsAsync
├── Database/
│   ├── Entities/
│   │   └── StudentOpenSubjectEntity.cs
│   └── Repositories/
│       └── StudentOpenSubjectRepository.cs     # Upsert 逻辑
└── Service/
    └── StudentManagementGrpcServiceImpl.cs     # SetStudentOpenSubjects gRPC 实现
```
