# OSS 对象管理 - 项目结构文档

## 1. 职责划分

| 组件 | 职责 |
|------|------|
| Common | 提供 IOssService 接口和 OSS 服务实现 |
| Service | gRPC 服务实现，封装 OSS 管理操作 |
| Database | 指纹仓储实现，查询已注册路径 |

## 2. 核心文件

```
backend/ruoyu.student/
├── Common/                                        # OSS 服务公共接口
│   └── Oss/
│       ├── IOssService.cs                        # OSS 服务接口
│       ├── S3OssService.cs                       # S3 兼容存储实现
│       └── LocalFileOssService.cs                 # 本地文件存储（开发/测试）
├── Database/
│   ├── Entities/
│   │   └── ImageFingerprintEntity.cs              # 指纹实体
│   ├── Repositories/
│   │   └── ImageFingerprintRepository.cs          # 指纹仓储实现
│   └── StudentDbContext.cs                        # 实体配置
└── Service/
    └── StudentManagementGrpcServiceImpl.cs         # gRPC 实现
        ├── ListOssObjects                         # 列出 OSS 对象
        ├── GetRegisteredOssPaths                  # 获取已注册路径
        ├── DeleteOssObject                        # 删除 OSS 对象
        ├── MoveOssObject                         # 移动 OSS 对象
        └── GetAllUploadRecords                    # 获取所有上传记录
```

## 3. 服务接口

### 3.1 ListOssObjects

列出指定桶中的所有对象。

```protobuf
rpc ListOssObjects(ListOssObjectsRequest) returns (ListOssObjectsResponse);
```

### 3.2 GetRegisteredOssPaths

获取所有已注册的 OSS 路径。

```protobuf
rpc GetRegisteredOssPaths(Empty) returns (GetRegisteredOssPathsResponse);
```

### 3.3 DeleteOssObject

删除指定的 OSS 对象。

```protobuf
rpc DeleteOssObject(DeleteOssObjectRequest) returns (BoolResponse);
```

### 3.4 MoveOssObject

移动 OSS 对象到指定桶。

```protobuf
rpc MoveOssObject(MoveOssObjectRequest) returns (MoveOssObjectResponse);
```

### 3.5 GetAllUploadRecords

管理员获取所有上传记录。

```protobuf
rpc GetAllUploadRecords(GetAllUploadRecordsRequest) returns (UploadRecordsPageResult);
```

## 4. 数据模型

### 4.1 OssObjectInfo

OSS 对象信息。

| 字段 | 类型 | 说明 |
|------|------|------|
| object_path | string | 对象路径 |
| size | long | 对象大小（字节） |
| last_modified | long | 最后修改时间（Unix 时间戳） |

### 4.2 OssBucket（枚举）

| 值 | 枚举 | 说明 |
|----|------|------|
| 1 | Unspecified | 未指定 |
| 2 | Mistakes | 错题桶 |
| 3 | Uploads | 上传桶 |
| 4 | Questions | 题目桶 |
| 5 | Others | 其他桶 |

## 5. 配置

| 配置项 | 说明 |
|--------|------|
| `Oss:Endpoint` | OSS 服务端点 |
| `Oss:AccessKey` | OSS 访问密钥 |
| `Oss:SecretKey` | OSS 密钥 |
| `Oss:BucketName` | 默认存储桶名称 |
| `USE_LOCAL_OSS` | 环境变量，设为 "1" 使用本地文件存储 |
| `OSS_LOCAL_PATH` | 本地存储路径（默认 "data/oss"） |
