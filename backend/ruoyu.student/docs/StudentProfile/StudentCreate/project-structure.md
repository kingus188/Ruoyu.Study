# 学生档案创建 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   └── StudentProfileModel.cs
│   ├── Repositories/
│   │   └── IStudentProfileRepository.cs
│   └── Services/
│       └── StudentProfileDomainService.cs  # CreateStudentAsync
├── Database/
│   ├── Entities/
│   │   └── StudentProfileEntity.cs
│   └── Repositories/
│       └── StudentProfileRepository.cs
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # CreateStudent gRPC 实现
```
