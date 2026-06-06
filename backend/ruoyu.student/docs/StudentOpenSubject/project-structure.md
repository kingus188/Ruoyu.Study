# 学生开放科目 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Domain | 定义开放科目模型、领域服务和仓储接口 |
| Database | 实现仓储、实体配置和数据库操作 |

## 2. 核心文件

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   └── StudentOpenSubjectModel.cs
│   ├── Repositories/
│   │   └── IStudentOpenSubjectRepository.cs
│   └── Services/
│       └── StudentOpenSubjectDomainService.cs
└── Database/
│   ├── Entities/
│   │   └── StudentOpenSubjectEntity.cs
│   └── Repositories/
│       └── StudentOpenSubjectRepository.cs
```

## 3. 数据模型

### 学生开放科目

| 字段 | 类型 | 说明 |
|------|------|
| StudentId | GUID | 主键 |
| SubjectId | int | 主键 |
