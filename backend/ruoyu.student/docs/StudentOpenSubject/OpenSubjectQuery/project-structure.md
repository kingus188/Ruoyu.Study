# 学生开放科目查询 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   └── StudentOpenSubjectModel.cs
│   ├── Repositories/
│   │   └── IStudentOpenSubjectRepository.cs
│   └── Services/
│       └── StudentOpenSubjectDomainService.cs  # GetOpenSubjectsAsync
└── Database/
    └── Repositories/
        └── StudentOpenSubjectRepository.cs
```
