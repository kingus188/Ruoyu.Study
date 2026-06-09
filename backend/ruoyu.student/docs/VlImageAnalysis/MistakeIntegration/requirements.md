# 错题服务集成 - 需求文档

## 1. 概述

VL 图片分析完成后，将结果提交到 Mistake 服务，由 Mistake 服务负责创建错题条目。

## 2. 功能需求

### 2.1 错题提交接口

| 项目 | 说明 |
|------|------|
| **接口名称** | SubmitMistakeUpload |
| **协议** | gRPC |
| **输入** | studentId、uploadRecordId、分组列表（subject、grade、image_indices、description） |
| **输出** | success、createdItemIds |
| **业务规则** | - 同一 source_upload_id 已存在 mistake_item 时直接返回现有列表 <br> - 每个分组创建一条 mistake_item <br> - image_paths 通过 source_upload_id 和 image_indices 解析 |

### 2.2 集成流程

1. VlUploadAnalyzer 分析上传记录，得到分组结果
2. IMistakeSubmitter 调用 Mistake gRPC 服务的 SubmitMistakeUpload
3. Mistake 服务根据分组创建错题条目
4. 返回创建的 mistake_item id 列表

### 2.3 幂等性

- 同一 source_upload_id 多次调用不会重复创建错题
- Mistake 服务内部检查：如果 source_upload_id 已存在 mistake_item，直接返回现有列表

## 3. gRPC 消息定义

```protobuf
message SubmitMistakeUploadRequest {
    string student_id = 1;
    string upload_record_id = 2;
    repeated MistakeGroup groups = 3;
}

message MistakeGroup {
    repeated int32 image_indices = 1;
    int32 subject = 2;
    int32 grade = 3;
    string description = 4;
}

message SubmitMistakeUploadResponse {
    bool success = 1;
    repeated string created_item_ids = 2;
}
```

## 4. 非功能需求

- gRPC 调用超时 30 秒
- 失败时记录错误日志但不抛出异常，让 Worker 标记 Completed
