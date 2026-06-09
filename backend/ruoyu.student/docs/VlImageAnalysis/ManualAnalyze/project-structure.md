# 手动触发分析 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
├── src/Service/
│   └── StudentManagementGrpcServiceImpl.cs  # AnalyzeUploadRecord 实现
├── src/Host/Services/
│   └── VlUploadAnalyzer.cs                  # 分析器实现
└── src/Contract/Protos/
    └── student.proto                         # gRPC 定义
```

## 2. gRPC 定义

```protobuf
rpc AnalyzeUploadRecord(AnalyzeUploadRecordRequest)
    returns (AnalyzeUploadRecordResponse);

message AnalyzeUploadRecordRequest { string record_id = 1; }

message AnalyzeUploadRecordResponse {
    bool success = 1;
    string error_message = 2;
    string raw_response = 3;
    repeated AnalyzeImageGroup groups = 4;
    bool skipped = 5;
    string prompt = 6;
    repeated string compressed_images = 7;
}
```

## 3. 服务调用流程

1. StudentManagementGrpcServiceImpl 接收请求
2. 查询上传记录详情
3. 调用 `IUploadAnalyzer.AnalyzeAsync`（与 Worker 相同的分析器）
4. 构造响应，包含 prompt 和 compressed_images（比 Worker 返回更详细）
5. 不修改数据库，不调用 Mistake 服务
