# 学生用户映射 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Domain | 定义映射模型、领域服务和仓储接口 |
| Database | 实现仓储、实体配置和数据库操作 |
| Service | gRPC 服务实现、请求/响应映射 |

## 2. 核心文件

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
│   ├── Repositories/
│   │   └── StudentUserMappingRepository.cs
│   └── StudentDbContext.cs
└── Service/
    └── StudentLearningGrpcServiceImpl.cs
```

## 3. 数据模型

### 学生用户关联

| 字段 | 类型 | 说明 |
|------|------|
| StudentId | GUID | 主键1 |
| UserId | string | 主键2，最大36字符 |

- **唯一约束**: (StudentId, UserId)

## 4. 服务依赖

- **StudentProfile**: 学生档案服务
