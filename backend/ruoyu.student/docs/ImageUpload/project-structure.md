# 图片上传管理 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Domain | 定义上传记录模型、指纹模型、领域服务和仓储接口 |
| Database | 实现仓储、实体配置和数据库操作 |
| Service | gRPC 服务实现、请求/响应映射 |
| Host | 配置服务依赖、启动 Worker |

## 2. 核心文件

```
backend/ruoyu.student/
├── Domain/
│   ├── Models/
│   │   ├── ImageUploadRecordModel.cs      # 上传记录领域模型
│   │   └── ImageFingerprintModel.cs       # 图片指纹领域模型
│   ├── Repositories/
│   │   ├── IImageUploadRecordRepository.cs
│   │   └── IImageFingerprintRepository.cs
│   └── Services/
│       └── ImageUploadDomainService.cs    # 上传业务逻辑
├── Database/
│   ├── Entities/
│   │   ├── ImageUploadRecordEntity.cs
│   │   └── ImageFingerprintEntity.cs
│   ├── Repositories/
│   │   ├── ImageUploadRecordRepository.cs
│   │   └── ImageFingerprintRepository.cs
│   └── StudentDbContext.cs                # 实体配置
├── Service/
│   └── StudentManagementGrpcServiceImpl.cs # gRPC 实现
└── Host/
    └── Services/
        └── UploadAnalysisWorker.cs         # 分析队列处理
```

## 3. 数据模型

### 3.1 上传记录

- **主键**: Id (GUID)
- **状态**: Pending/Processing/Completed/Failed/Returned
- **图片路径**: JSONB 数组（最多 9 条）
- **旋转角度**: JSONB 数组（与图片路径索引对应）
- **学生关联**: StudentId
- **时间戳**: CreatedAt, UpdatedAt（并发控制）

### 3.2 图片指纹

- **主键**: Id (GUID)
- **唯一约束**: StudentId + Hash
- **哈希**: SHA256（防止重复上传）
- **关联**: UploadRecordId, ImageIndex
- **存储**: OssPath

## 4. 状态流转

```
创建 → Pending → [Enqueue] → Processing → [分析完成] → Completed
                                    ↓
                                 Failed
                                    ↓
                              [管理员处理] → Returned
```

## 5. 配置

| 配置项 | 说明 |
|--------|------|
| `ConnectionStrings:StudentDb` | PostgreSQL 连接字符串 |
