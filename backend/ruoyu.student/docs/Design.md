# 学生学习 gRPC 服务 - 设计文档

> 本文档主要描述 `ruoyu.student` 的服务内部设计。
> 若要理解它在整套系统中的上下游关系、关键跨服务时序和数据归属，请同时阅读：
> [SystemContext.md](./SystemContext.md) ｜ [Integration.md](./Integration.md) ｜ [KeyFlows.md](./KeyFlows.md) ｜ [DataOwnership.md](./DataOwnership.md)

## 1. 架构设计

### 1.1 分层架构

本解决方案采用清晰的分层架构，包含五个项目：

```
+---------------------------------------------------+
|  Host (Ruoyu.Study.Student.Host)                  |
|  - ASP.NET Core gRPC 服务器                        |
|  - 依赖注入配置                                     |
|  - 健康检查                                         |
+---------------------------------------------------+
|  Service (Ruoyu.Study.Student.Service)            |
|  - gRPC 服务实现                                    |
|  - 请求/响应映射 (Mapster)                          |
|  - 输入验证                                         |
+---------------------------------------------------+
|  Domain (Ruoyu.Study.Student.Domain)              |
|  - 领域模型                                         |
|  - 领域服务 (业务逻辑)                               |
|  - 仓储接口                                         |
+---------------------------------------------------+
|  Database (Ruoyu.Study.Student.Database)          |
|  - Entity Framework Core DbContext                 |
|  - 实体配置                                         |
|  - 仓储实现                                         |
|  - 工作单元                                         |
+---------------------------------------------------+
|  Contract (Ruoyu.Study.Student.Contract)          |
|  - Protocol Buffer 定义                             |
|  - 共享 DTO 和枚举                                  |
+---------------------------------------------------+
```

### 1.2 项目依赖关系

```
Host --> Service --> Domain --> Contract
  |       |          |
  |       |          v
  |       +----> Database --> Domain --> Contract
  |
  +------------> Database --> Domain --> Contract
```

### 1.3 职责划分

| 项目 | 职责 |
|------|------|
| Contract | 定义 gRPC 契约、消息类型和枚举，供所有层引用 |
| Domain | 定义领域模型、业务逻辑和仓储接口，不依赖具体技术实现 |
| Database | 实现仓储接口，提供 EF Core 和 PostgreSQL 的数据访问 |
| Service | 实现 gRPC 服务，处理请求映射、验证并调用领域服务 |
| Host | 应用程序入口，配置依赖注入、中间件和启动服务 |

### 1.4 本文档边界

本文件重点回答以下问题：

- `ruoyu.student` 自身怎么分层
- 领域模型和表结构如何组织
- 服务内部有哪些核心流程

本文件不重点展开以下内容：

- `user_portal` / `teacher_portal` / `admin_portal` 如何调用本服务
- `ruoyu.mistake` 与本服务的双向协作边界
- Identity、OSS、VL 作为外部依赖时的系统级关系

这些内容见：

- [SystemContext.md](./SystemContext.md)
- [Integration.md](./Integration.md)
- [KeyFlows.md](./KeyFlows.md)
- [DataOwnership.md](./DataOwnership.md)

---

## 2. 数据模型设计

### 2.1 学生档案 (Student Profile)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| Name | string | 最大 100 字符, 必填 | 学生姓名 |
| Grade | int | | 年级 |
| CreatedAt | DateTime | | 记录创建时间戳 |
| UpdatedAt | DateTime | 并发检查 | 最后更新时间戳 |

### 2.2 学生用户关联 (Student User Mapping)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| StudentId | GUID | 主键, 外键 | 学生唯一标识符 |
| UserId | string | 主键, 最大 36 字符 | 平台用户唯一标识符（来源于 QuantumZhou.Identity） |
| IsDefault | bool | | 是否为该用户的默认学生 |

**说明**：
- 该表实现学生与用户的**多对多**归属关系
- 一个学生可以关联多个用户
- 一个用户可以关联多个学生
- 学生必须至少关联一个用户
- 每个用户可以设置一个默认学生

### 2.3 学生开放学科 (Student Open Subject)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| StudentId | GUID | 外键, 必填 | 学生引用 |
| Subject | int | 必填 | 学科（枚举值, 1-9） |
| OpenStartDate | DateOnly | 必填 | 开放开始日期 |
| OpenEndDate | DateOnly? | | 开放结束日期，NULL 表示永久有效 |
| CreatedAt | DateTime | | 创建时间 |
| UpdatedAt | DateTime | | 最后更新时间 |

**唯一约束**: (StudentId, Subject)

### 2.4 图片上传记录 (Image Upload Record)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| StudentId | string | 最大 36 字符, 必填 | 学生引用 |
| Status | int | | 状态：1=Pending, 2=Processing, 3=Completed, 4=Failed, 5=Returned |
| ImagePaths | string[] (JSONB) | 必填 | 上传图片的 OSS 路径（最多 9 张） |
| ImageRotations | int[] (JSONB) | | 每张图片的旋转角度（0/90/180/270） |
| Comments | string | | 用户备注 |
| Version | int | 并发检查 | 乐观锁版本号 |
| CreatedAt | DateTime | | 记录创建时间戳 |
| UpdatedAt | DateTime | | 最后更新时间戳 |

**重要设计**：
- 该表是**纯图片容器**，**不携带** subject / grade / classification 字段。
- 一次上传最多 **9 张图片**（由 `UploadImagesByPaths` 在服务端强校验）。
- `ImagePaths` 数组的索引顺序即为上传时的顺序（即"原始索引"）。
- `ImagePaths` 是否为空是判断"上传记录是否处理完毕"的唯一信号。
- 一条上传记录可对应 0..N 条 `mistake_item`（通过 `mistake_item.source_upload_id` 关联）。

### 2.5 图片指纹 (Image Fingerprint)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| Hash | string | 最大 64 字符, 必填 | 图片 SHA256 哈希 |
| StudentId | string | 最大 36 字符, 必填 | 学生引用 |
| UploadRecordId | GUID | 外键, 级联删除 | 上传记录引用 |
| ImageIndex | int | | 图片在上传记录中的原始索引 |
| OssPath | string | 必填 | OSS 路径 |
| CreatedAt | DateTime | | 创建时间 |

**唯一约束**: (StudentId, Hash)

### 2.6 实体关系

- 一个学生档案可以关联多个用户（多对多，通过 StudentUserMapping 表）
- 一个用户可以关联多个学生档案（多对多，通过 StudentUserMapping 表）
- 一个学生档案可以有多个开放学科记录（一对多）
- 一个学生档案可以有多条图片上传记录（一对多）
- 一条上传记录对应 0..N 个 `mistake_item`（通过 `mistake_item.source_upload_id`）
- 一条上传记录对应 N 个 `image_fingerprint`（通过 `image_fingerprint.upload_record_id`）

---

## 2A. 上传分析流程设计（VL 模型 + 手动分配双轨）

### 2A.1 流程概览

```
            ┌─────────────────┐
            │  学生上传 1~9 张 │
            └────────┬────────┘
                     ↓
        ┌────────────────────────┐
        │  image_upload_record   │  Status=Completed
        │  (image_paths 填充)    │  ImagePaths=[p0..p8]
        └────────────┬───────────┘
                     ↓ Enqueue
            ┌────────────────┐
            │ UploadAnalysis │
            │    Worker      │
            └────────┬───────┘
                     ↓
        ┌────────────┴────────────┐
        ↓                         ↓
┌───────────────┐         ┌───────────────┐
│  VL 模型分析   │         │  VL 未配置    │
│  (可选)        │         │  (跳过)       │
└──────┬────────┘         └──────┬────────┘
       ↓ 按图片内容分组          ↓ 等待管理员
       │                         │
       ↓                         ↓
   N 组图片               ┌──────────────────┐
   ┌───┴───┐              │  Admin Portal    │
   │ 每组  │              │  手动分配        │
   │ →Mistake│              │  (按图片粒度)    │
   │ item  │              └────────┬─────────┘
   └───────┘                       │
                                   ↓
                          N 组图片 → Mistake item
                                   ↓
                          待教师审核...
                                   ↓
                  ReviewMistakeItem (逐条)
                                   ↓
                  CompleteUploadReview (整批)
                                   ↓
                  MistakeService → StudentService
                  RemoveImagesFromRecord(imagePaths)
                                   ↓
                  image_paths -= imagePaths
                                   ↓
                  image_paths 为空? ─ 是 → 删除整条记录
```

### 2A.2 VL 模型分析契约

`IUploadAnalyzer.AnalyzeAsync(studentId, imagePaths)` 返回值扩展：

```csharp
public class AnalysisResult
{
    public bool Skipped { get; set; }                      // true 表示 VL 未配置或被跳过
    public List<ImageGroup> Groups { get; set; } = new();  // 拆分后的图片组
    public string? RawResponse { get; set; }
}

public class ImageGroup
{
    public List<int> ImageIndices { get; set; } = new();   // 该组包含的原始图片索引
    public int Subject { get; set; }                        // 学科 (1-9)
    public int Grade { get; set; }                          // 年级 (1-12)
    public string? Description { get; set; }                // VL 简短描述（用于记录/调试）
}
```

**VL Prompt 要求**：
- 输入：1~9 张图片（base64 编码）。
- 输出：JSON 数组，每个元素表示一组图片 + 学科/年级：
  ```json
  [
    { "imageIndices": [0, 1], "subject": 1, "grade": 7, "description": "..." },
    { "imageIndices": [2],    "subject": 3, "grade": 7, "description": "..." }
  ]
  ```
- `imageIndices` 必须覆盖 `[0, count-1]` 全部索引（VL 需要保证拆分后的并集等于全集）。
- 拆分不出来的图片应归到一组"unknown"（subject/grade 为 0 → 等待管理员手动调整）。

### 2A.3 Worker 行为

| 条件 | 行为 |
|------|------|
| VL 未配置 (`VlAnalyzerOptions.IsConfigured = false`) | 直接置为 Completed，enqueue 但不入库分组 |
| VL 调用成功且返回 N 组 | 对每组调用 `MistakeService.SubmitMistakeUpload` → 记录日志 + 标记 Completed |
| VL 调用失败/超时 | 标记 `Failed`，**不**回滚 record（允许管理员手动分配兜底） |
| 同 `source_upload_id` 已存在 mistake_item | 跳过创建（避免重复），仅记录日志 |

### 2A.4 错误处理与幂等性

- VL 分析失败 → `Status = Failed`（不删除记录），但允许管理员手动分配。
- 同一 record 被重复 enqueue → Worker 通过 `Status != Pending` 早退。
- Mistake 服务的 `SubmitMistakeUpload` 已是幂等的：若 `source_upload_id` 已存在 mistake_item 直接返回现有列表。

---

## 2B. 图片迁移与上传记录自动清理

### 2B.1 gRPC 契约

```protobuf
message RemoveImagesFromRecordRequest {
  string record_id = 1;
  string student_id = 2;
  repeated string image_paths = 3;   // 需要移除的图片路径
}

message RemoveImagesFromRecordResponse {
  bool success = 1;
  string error_message = 2;
  bool record_deleted = 3;            // image_paths 清空后整条记录被删除
  int32 remaining_image_count = 4;
}
```

### 2B.2 域服务实现

`ImageUploadDomainService.RemoveImagesFromRecordAsync`：

1. 加载 record（不存在则返回 `Success = false`）。
2. 校验 `Status != Processing`（处理中禁止修改）。
3. 计算 `remaining = record.ImagePaths - imagePathsToRemove`、`removed = record.ImagePaths ∩ imagePathsToRemove`。
4. 若 `remaining.Count == 0`：
   - 删除 `image_fingerprint` 中全部记录。
   - 删除 `image_upload_record` 整条记录。
   - 删除 OSS 中 `removed` 全部文件。
   - 返回 `RecordDeleted = true, RemainingImageCount = 0`。
5. 否则：
   - 更新 `record.ImagePaths = remaining`。
   - 删除 `image_fingerprint` 中匹配 `removed` 的记录。
   - 删除 OSS 中 `removed` 全部文件。
   - 返回 `RecordDeleted = false, RemainingImageCount = remaining.Count`。

### 2B.3 调用方

| 调用方 | 触发时机 | 传入的 image_paths |
|--------|----------|------------------|
| MistakeService.CompleteUploadReview | 教师整批审核完成时 | 所有 `Confirmed` 和 `Rejected` 的 mistake_item 中引用的图片路径 |
| Admin Portal | 管理员手动删除某张图片 | 单张图片路径 |
| Student Portal | 学生手动删除某张图片 | 单张图片路径 |

---

## 3. gRPC 服务契约设计

本服务定义了两个 gRPC 服务：

### 3.1 StudentLearningGrpcService — 图片上传

面向学生端的图片上传功能，包含上传、查询、删除、旋转等操作。

```protobuf
service StudentLearningGrpcService {
  // Image Upload
  rpc UploadImages(UploadImagesRequest) returns (UploadImagesResponse);
  rpc UploadImagesByPaths(UploadImagesByPathsRequest) returns (UploadImagesResponse);
  rpc GetUploadRecord(GetUploadRecordRequest) returns (UploadRecordDto);
  rpc GetUploadRecords(GetUploadRecordsRequest) returns (UploadRecordsPageResult);
  rpc DeleteUploadRecord(DeleteUploadRecordRequest) returns (BoolResponse);
  rpc RemoveImageFromRecord(RemoveImageFromRecordRequest) returns (RemoveImageFromRecordResponse);
  rpc RemoveImagesFromRecord(RemoveImagesFromRecordRequest) returns (RemoveImagesFromRecordResponse);
  rpc CheckImagesExist(CheckImagesExistRequest) returns (CheckImagesExistResponse);
  rpc AppendImagesToRecord(AppendImagesToRecordRequest) returns (AppendImagesToRecordResponse);
  rpc MarkUploadRecordCompleted(MarkUploadRecordCompletedRequest) returns (BoolResponse);
  rpc CreateReturnedRecord(CreateReturnedRecordRequest) returns (UploadImagesResponse);
  rpc ResetUploadRecordStatus(ResetUploadRecordStatusRequest) returns (BoolResponse);
  rpc MarkUploadRecordAsReturned(MarkUploadRecordAsReturnedRequest) returns (BoolResponse);
  rpc DeleteUploadRecordAfterReview(DeleteUploadRecordAfterReviewRequest) returns (BoolResponse);
  rpc RotateUploadImage(RotateUploadImageRequest) returns (BoolResponse);
}
```

### 3.2 StudentManagementGrpcService — 学生管理与运维

面向管理员的后台管理功能，包含学生 CRUD、用户关联、学科开放、OSS 数据查询和 VL 分析调试。

```protobuf
service StudentManagementGrpcService {
  // Student CRUD
  rpc CreateStudent(CreateStudentRequest) returns (StudentDto);
  rpc GetStudent(GetStudentRequest) returns (StudentDto);
  rpc UpdateStudent(UpdateStudentRequest) returns (BoolResponse);
  rpc DeleteStudent(DeleteStudentRequest) returns (BoolResponse);
  rpc ListStudents(ListStudentsRequest) returns (PagedStudentResponse);

  // User Account Management
  rpc GetIdentityAccountsByStudentId(GetAccountsByStudentIdRequest) returns (AccountListResponse);
  rpc LinkIdentityAccountToStudent(LinkAccountRequest) returns (BoolResponse);
  rpc UnlinkIdentityAccountFromStudent(UnlinkAccountRequest) returns (BoolResponse);
  rpc GetStudentsByIdentityAccountId(GetStudentsByAccountIdRequest) returns (StudentListResponse);
  rpc SetDefaultStudent(SetDefaultStudentRequest) returns (BoolResponse);

  // Open Subjects Management
  rpc GetStudentOpenSubjects(GetStudentOpenSubjectsRequest) returns (OpenSubjectsResponse);
  rpc SetStudentOpenSubjects(SetOpenSubjectsRequest) returns (BoolResponse);
  rpc GetAvailableSubjects(Empty) returns (AvailableSubjectsResponse);

  // OSS Data Query
  rpc ListOssObjects(ListOssObjectsRequest) returns (ListOssObjectsResponse);
  rpc GetRegisteredOssPaths(Empty) returns (GetRegisteredOssPathsResponse);
  rpc DeleteOssObject(DeleteOssObjectRequest) returns (BoolResponse);
  rpc MoveOssObject(MoveOssObjectRequest) returns (MoveOssObjectResponse);

  // 获取上传记录列表（管理员用）
  rpc GetAllUploadRecords(GetAllUploadRecordsRequest) returns (UploadRecordsPageResult);

  // 手动触发 VL 图片分析（管理员调试用）
  rpc AnalyzeUploadRecord(AnalyzeUploadRecordRequest) returns (AnalyzeUploadRecordResponse);
}
```

### 3.3 关键消息类型

**通用类型**:
```protobuf
message BoolResponse { bool success = 1; string error_message = 2; }
message IdRequest { string id = 1; }
message Empty {}
```

**学生 DTO**:
```protobuf
message StudentDto {
  string id = 1;
  string name = 2;
  Grade grade = 3;
  repeated string identity_account_ids = 4;
  int64 created_at = 5;
  int64 updated_at = 6;
  bool is_default = 7;
}
```

**上传记录 DTO**:
```protobuf
message UploadRecordDto {
  string id = 1;
  string student_id = 2;
  UploadStatus status = 3;
  repeated string image_paths = 4;
  string comments = 5;
  string created_at = 6;
  string updated_at = 7;
  repeated int32 image_rotations = 8;
}
```

**VL 分析结果**:
```protobuf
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

### 3.4 枚举定义

```protobuf
enum Grade {
  GRADE_UNSPECIFIED = 0;
  GRADE_PRIMARY_1 = 1;   // ... 到 GRADE_HIGH_3 = 12
}

enum Subject {
  SUBJECT_UNSPECIFIED = 0;
  CHINESE = 1; MATHEMATICS = 2; ENGLISH = 3;
  PHYSICS = 4; CHEMISTRY = 5; BIOLOGY = 6;
  HISTORY = 7; GEOGRAPHY = 8; POLITICS = 9;
}

enum UploadStatus {
  UPLOAD_STATUS_UNSPECIFIED = 0;
  PENDING = 1; PROCESSING = 2; COMPLETED = 3;
  FAILED = 4; RETURNED = 5;
}

enum OssBucket {
  OSS_BUCKET_UNSPECIFIED = 0;
  MISTAKES = 1; UPLOADS = 2; QUESTIONS = 3;
}
```

---

## 4. 技术栈

| 组件 | 技术 | 版本 |
|-----------|------------|---------|
| 框架 | .NET | 8.0 |
| 通信 | gRPC (ASP.NET Core) | 2.62.0 |
| ORM | Entity Framework Core | 8.0.11 |
| 数据库 | PostgreSQL | (通过 Npgsql EF provider 8.0.11) |
| 映射 | Mapster | 10.0.6 |
| 测试 | xUnit | 2.6.6 |
| 模拟 | Moq | 4.20.70 |
| 代码覆盖率 | coverlet | 6.0.0 |

---

## 5. 测试设计

### 5.1 单元测试覆盖

- **StudentProfileDomainService**
  - 使用有效数据创建档案并关联用户
  - 通过 ID 查询档案（包含关联用户）
  - 更新档案及用户关联
  - 查询用户下的学生列表

- **StudentUserMappingDomainService**
  - 关联用户到学生
  - 解除用户与学生的关联
  - 查询学生的关联用户列表
  - 阻止解除最后一个用户关联
  - 设置和切换默认学生

- **StudentOpenSubjectDomainService**
  - 设置学生开放学科
  - 查询学生开放学科（支持仅查询有效学科）
  - 查询可用学科列表

- **ImageUploadDomainService**
  - 上传图片并去重检测
  - 追加图片到现有记录
  - 移除图片（含空记录自动删除）
  - 上传记录状态管理
  - 图片旋转操作

### 5.2 测试基础设施

- 内存 SQLite 数据库用于隔离测试执行
- 仓储模式便于模拟和测试
- TestBase 类提供共享的测试上下文设置

---

## 6. 部署与运维设计

### 6.1 健康检查

服务通过 `Grpc.AspNetCore.HealthChecks` 暴露 gRPC 健康检查。

### 6.2 配置

- 数据库连接字符串：`ConnectionStrings:StudentDb`
- PostgreSQL 是主要的数据库提供程序

---

## 7. 文档历史

| 版本 | 日期 | 作者 | 变更 |
|---------|------|--------|---------|
| 1.0 | 2026-04-26 | 架构团队 | 初始设计文档 |
| 1.1 | 2026-04-26 | 架构团队 | 学生档案表移除 CurrentScore 和 Level 字段 |
| 1.2 | 2026-04-26 | 架构团队 | 引入学生用户关联表及多对多归属关系，用户ID来源于 QuantumZhou.Identity |
| 1.3 | 2026-06-08 | 架构团队 | 移除 checkin 功能；同步 gRPC 服务契约至实际实现；移除未实现的 WinForm 管理后台设计 |
