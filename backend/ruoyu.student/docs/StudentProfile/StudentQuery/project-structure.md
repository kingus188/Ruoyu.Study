# 学生档案查询 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   └── Services/
│       └── StudentProfileDomainService.cs  # GetStudentAsync, ListStudentsAsync
├── Database/
│   └── Repositories/
│       └── StudentProfileRepository.cs
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # GetStudent, ListStudents gRPC 实现
```
