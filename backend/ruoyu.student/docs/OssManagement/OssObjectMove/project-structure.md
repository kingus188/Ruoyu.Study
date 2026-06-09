# OSS 对象移动 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── Common/
│   └── Oss/
│       └── IOssService.cs          # Copy/Delete 接口
└── Service/
    └── StudentManagementGrpcServiceImpl.cs  # MoveOssObject gRPC 实现
```

## 2. 执行流程

1. 计算目标路径（根据桶类型转换前缀）
2. `_ossService.CopyAsync(sourcePath, newPath)` 复制到目标位置
3. `_ossService.DeleteAsync(sourcePath)` 删除源文件
4. 返回新路径
