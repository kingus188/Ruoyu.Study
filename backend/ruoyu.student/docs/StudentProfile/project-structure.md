# 学生档案管理 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Domain | 定义学生档案模型、领域服务和仓储接口 |
| Database | 实现仓储、实体配置和数据库操作 |
| Service | gRPC 服务实现、请求/响应映射 |

## 2. 核心文件

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   └── StudentProfileModel.cs  # 档案领域模型
│   ├── Repositories/
│   │   └── IStudentProfileRepository.cs
│   └── Services/
│       └── StudentProfileDomainService.cs
├── Database/
│   ├── Entities/
│   │   └── StudentProfileEntity.cs
│   ├── Repositories/
│   │   └── StudentProfileRepository.cs
│   └── StudentDbContext.cs
└── Service/
    └── StudentLearningGrpcServiceImpl.cs
```

## 3. 数据模型

### 学生档案

| 字段 | 类型 | 说明 |
|------|------|------|
| Id | GUID | 主键 |
| Name | string | 姓名，最大100字符 |
| Grade | int | 年级，1-12 |
| CreatedAt | DateTime | 创建时间 |
| UpdatedAt | DateTime | 更新时间（并发控制） |

## 4. 枚举

| 枚举 | 值 |
|------|-----|
| StudentLevel | LOW=0, MEDIUM=1, HIGH=2 |

## 5. 服务依赖

- **StudentUserMapping**: 管理学生与用户的多对多关联
