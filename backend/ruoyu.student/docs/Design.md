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

**说明**：
- 该表实现学生与用户的**多对多**归属关系
- 一个学生可以关联多个用户
- 一个用户可以关联多个学生
- 学生必须至少关联一个用户

### 2.3 打卡 (Check-In)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| StudentId | string | 最大 36 字符, 必填 | 学生引用 |
| Date | string | 最大 10 字符, 必填 | 打卡日期 (yyyy-MM-dd) |
| IsCompleted | bool | | 是否所有项目都已完成 |
| CreatedAt | DateTime | | 记录创建时间戳 |

**唯一约束**: (StudentId, Date)

### 2.4 打卡项目 (Check-In Item)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| CheckInId | GUID | 外键 | 打卡记录引用 |
| Type | int | | 项目类型 (0=单词拼写, 1=中文意思, 2=原文背诵) |
| IsCompleted | bool | | 该项目是否已完成 |
| CompletedAt | DateTime? | | 完成时间戳 |

### 2.5 图片上传记录 (Image Upload Record)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| StudentId | string | 最大 36 字符, 必填 | 学生引用 |
| Status | int | | 状态：1=Pending, 2=Processing, 3=Completed, 4=Failed, 5=Returned |
| ImagePaths | string[] (JSONB) | 必填 | 上传图片的 OSS 路径（最多 9 张） |
| ImageRotations | int[] (JSONB) | | 每张图片的旋转角度（0/90/180/270） |
| Comments | string | | 用户备注 |
| CreatedAt | DateTime | | 记录创建时间戳 |
| UpdatedAt | DateTime | 并发检查 | 最后更新时间戳 |

**重要设计**：
- 该表是**纯图片容器**，**不携带** subject / grade / classification 字段。
- 一次上传最多 **9 张图片**（由 `UploadImagesByPaths` 在服务端强校验）。
- `ImagePaths` 数组的索引顺序即为上传时的顺序（即"原始索引"）。
- `ImagePaths` 是否为空是判断"上传记录是否处理完毕"的唯一信号。
- 一条上传记录可对应 0..N 条 `mistake_item`（通过 `mistake_item.source_upload_id` 关联）。

### 2.6 图片指纹 (Image Fingerprint)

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

### 2.7 实体关系

- 一个学生档案可以有多个打卡记录（一对多）
- 一个打卡记录包含三个打卡项目（一对多，级联删除）
- 一个学生档案可以关联多个用户（多对多，通过 StudentUserMapping 表）
- 一个用户可以关联多个学生档案（多对多，通过 StudentUserMapping 表）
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

### 3.1 服务定义

```protobuf
service StudentLearningGrpcService {
  // Student Profile Management
  rpc CreateStudentProfile(CreateStudentProfileRequest) returns (StudentProfileDto);
  rpc UpdateStudentProfile(UpdateStudentProfileRequest) returns (BoolResponse);
  rpc GetStudentProfile(IdRequest) returns (StudentProfileDto);
  rpc GetStudentLevel(GetStudentLevelRequest) returns (StudentLevelResponse);

  // Student-User Mapping Management
  rpc LinkUserToStudent(LinkUserToStudentRequest) returns (BoolResponse);
  rpc UnlinkUserFromStudent(UnlinkUserFromStudentRequest) returns (BoolResponse);
  rpc GetStudentsByUserId(GetStudentsByUserIdRequest) returns (StudentProfileListDto);
  rpc GetUsersByStudentId(IdRequest) returns (UserIdListResponse);

  // Daily Check-In
  rpc CreateDailyCheckIn(CreateDailyCheckInRequest) returns (DailyCheckInDto);
  rpc CompleteCheckIn(CompleteCheckInRequest) returns (BoolResponse);
  rpc GetConsecutiveDays(IdRequest) returns (ConsecutiveDaysResponse);
  rpc GetCheckInCalendar(GetCheckInCalendarRequest) returns (CheckInCalendarResponse);
  rpc GetTodayCheckInStatus(IdRequest) returns (TodayCheckInStatusResponse);

  // Learning Stats
  rpc GetLearningStats(IdRequest) returns (LearningStatsResponse);
}
```

### 3.2 消息定义（新增）

```protobuf
// Student Profile with associated user IDs
message StudentProfileDto {
  string id = 1;
  string name = 2;
  int32 grade = 3;
  repeated string user_ids = 4;    // Associated user IDs from QuantumZhou.Identity
  string created_at = 5;
  string updated_at = 6;
}

message StudentProfileListDto {
  repeated StudentProfileDto profiles = 1;
}

// Student-User Mapping Requests
message LinkUserToStudentRequest {
  string student_id = 1;
  string user_id = 2;
}

message UnlinkUserFromStudentRequest {
  string student_id = 1;
  string user_id = 2;
}

message GetStudentsByUserIdRequest {
  string user_id = 1;
}

message UserIdListResponse {
  repeated string user_ids = 1;
}
```

### 3.3 枚举定义

```protobuf
enum StudentLevel {
  LOW = 0;      // 分数 < 90
  MEDIUM = 1;   // 90 <= 分数 < 120
  HIGH = 2;     // 分数 >= 120
}

enum CheckInItemType {
  SPELLING = 0;    // 单词拼写
  MEANING = 1;     // 中文意思
  RECITATION = 2;  // 原文背诵
}
```

---

## 4. 技术栈

| 组件 | 技术 | 版本 |
|-----------|------------|---------|
| 框架 | .NET | 8.0 |
| 通信 | gRPC (ASP.NET Core) | 2.62.0 |
| ORM | Entity Framework Core | 8.0.4 |
| 数据库 | PostgreSQL | (通过 Npgsql EF provider 8.0.4) |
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

- **CheckInDomainService**
  - 创建每日打卡并自动生成项目
  - 同一天重复打卡的阻止
  - 项目完成和打卡自动完成
  - 今日打卡状态查询
  - 无打卡记录时的连续天数计算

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

## 7. 学生管理后台工具设计

### 7.1 工具定位

学生管理后台工具是一个**WinForm 桌面应用程序**，部署在管理员的工作电脑上，通过图形界面直观管理学生档案和学生-用户归属关系。与 gRPC 服务并行存在，用于管理员日常操作和批量管理。

### 7.2 项目结构

```
tools/
└── Student.Admin.Desktop/
    ├── Program.cs                           # 入口程序
    ├── MainForm.cs                          # 主窗体
    ├── Forms/
    │   ├── StudentListForm.cs               # 学生列表窗体
    │   ├── AddStudentForm.cs                # 添加/编辑学生窗体
    │   └── UserMappingForm.cs               # 学生-用户关系管理窗体
    ├── Services/
    │   └── AdminStudentService.cs           # 业务逻辑服务
    └── Student.Admin.Desktop.csproj
```

### 7.3 界面设计

#### 7.3.1 主窗体 (MainForm)

主窗体作为导航入口，包含顶部菜单栏和状态栏：

```
+----------------------------------------------------------+
|  学生学习管理系统                    [文件] [帮助]         |
+----------------------------------------------------------+
|                                                          |
|   +----------------+  +----------------+                |
|   |  📋 学生管理    |  |  🔗 关系管理    |                |
|   |                |  |                |                |
|   |  打开学生列表   |  |  管理学生-用户  |                |
|   |  添加新学生     |  |  关联关系       |                |
|   |                |  |                |                |
|   +----------------+  +----------------+                |
|                                                          |
+----------------------------------------------------------+
|  状态: 已连接到数据库  |  当前用户: Admin                  |
+----------------------------------------------------------+
```

#### 7.3.2 学生列表窗体 (StudentListForm)

以表格形式展示所有学生，支持搜索、分页和双击编辑：

```
+----------------------------------------------------------+
|  学生列表                                    [+ 添加学生]  |
+----------------------------------------------------------+
|  搜索: [________________]  年级: [全部 ▼]  [🔍 查询]      |
+----------------------------------------------------------+
|  ID          | 姓名    | 年级 | 关联用户数 | 创建时间     |
|--------------|---------|------|------------|-------------|
|  550e84...   | 张三    | 3    | 2          | 2026-04-26  |
|  660f95...   | 李四    | 5    | 1          | 2026-04-25  |
|  ...         | ...     | ...  | ...        | ...         |
+----------------------------------------------------------+
|  [< 上一页]  第 1 / 5 页  [下一页 >]    共 48 条记录      |
+----------------------------------------------------------+
```

**功能**:
- **搜索框**: 按姓名模糊搜索
- **年级过滤**: 下拉框筛选特定年级
- **表格列**: ID、姓名、年级、关联用户数、创建时间
- **双击行**: 打开编辑学生窗体
- **右键菜单**: 编辑 / 删除 / 管理用户关联
- **分页控件**: 上一页/下一页，显示总页数和总记录数

#### 7.3.3 添加/编辑学生窗体 (AddStudentForm)

表单式界面，用于创建新学生或编辑现有学生：

```
+----------------------------------------------------------+
|  添加学生                                    [X]          |
+----------------------------------------------------------+
|                                                          |
|   学生姓名:  [________________________]  *必填           |
|                                                          |
|   年级:      [三年级 ▼]                                  |
|                                                          |
|   关联用户:  [user-001                    ] [+ 添加]     |
|              [user-002                    ] [- 移除]     |
|              [________________________    ]               |
|                                                          |
|   * 至少关联一个用户                                     |
|                                                          |
|                              [取消]  [💾 保存]           |
+----------------------------------------------------------+
```

**字段**:
| 控件 | 说明 |
|------|------|
| 学生姓名 | TextBox，必填，最大 100 字符 |
| 年级 | ComboBox，下拉选择 1-12 年级 |
| 关联用户 | 可动态添加/移除的 TextBox 列表，至少保留一个 |

**业务规则**:
- 姓名不能为空
- 至少提供一个有效的用户 ID
- 编辑模式下可修改姓名、年级，增删用户关联
- 删除最后一个用户关联时弹出警告阻止

#### 7.3.4 学生-用户关系管理窗体 (UserMappingForm)

独立窗体，专门管理某个学生或某个用户的关联关系：

```
+----------------------------------------------------------+
|  学生-用户关系管理                             [X]        |
+----------------------------------------------------------+
|  查询方式:  (•) 按学生查询   ( ) 按用户查询               |
+----------------------------------------------------------+
|  学生ID:   [550e8400-e29b-41d4-a716-446655440000] [查询] |
+----------------------------------------------------------+
|  学生姓名: 张三 (三年级)                                  |
|                                                          |
|  当前关联用户:                                           |
|  +------------------------+  [+ 添加用户]                |
|  | ☑ user-001             |  [- 移除选中]                |
|  | ☑ user-002             |                             |
|  | ☐ user-003             |                             |
|  +------------------------+                             |
|                                                          |
|  [关闭]                                                  |
+----------------------------------------------------------+
```

**功能**:
- **切换查询模式**: 按学生查关联用户 / 按用户查关联学生
- **关联列表**: 显示当前关联关系，支持复选框多选
- **添加用户**: 弹出输入框输入新用户 ID，验证后添加
- **移除选中**: 移除选中的关联，保留至少一个关联时阻止操作
- **实时刷新**: 操作后自动刷新列表

### 7.4 技术实现

#### 7.4.1 数据库访问

工具直接引用 `Ruoyu.Study.Student.Database` 项目，复用 `StudentDbContext` 和仓储实现：

```csharp
// Program.cs 依赖注入
var services = new ServiceCollection();
services.AddDbContext<StudentDbContext>(options =>
    options.UseNpgsql(configuration.GetConnectionString("StudentDb")));
services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
services.AddScoped<IStudentUserMappingRepository, StudentUserMappingRepository>();
services.AddScoped<IUnitOfWork, UnitOfWork>();
services.AddScoped<AdminStudentService>();
```

#### 7.4.2 与 gRPC 服务的关系

| 对比项 | gRPC 服务 | 管理后台 WinForm 工具 |
|--------|-----------|----------------------|
| 使用者 | 前端应用 / 其他微服务 | 平台管理员 |
| 交互方式 | API 远程调用 | 本地图形界面操作 |
| 网络依赖 | 需要服务可达 | 仅需数据库可达 |
| 适用场景 | 运行时业务操作 | 日常管理、批量操作、数据查看 |
| 权限控制 | 通过 Identity 服务鉴权 | 通过操作系统权限 + 数据库凭证控制 |
| 用户体验 | 面向程序调用 | 面向人类操作，直观友好 |

### 7.5 部署与使用

#### 7.5.1 配置文件

```json
{
  "ConnectionStrings": {
    "StudentDb": "Host=localhost;Database=ruoyu_study_student;Username=admin;Password=***"
  }
}
```

#### 7.5.2 使用场景示例

**场景 1: 新学期批量导入学生**

管理员打开"添加学生"窗体，依次填写姓名、选择年级、添加关联用户，点击保存。重复操作完成批量录入。支持从剪贴板粘贴用户 ID 列表快速添加。

**场景 2: 修正学生-用户关联错误**

1. 在学生列表窗体搜索到目标学生，双击打开编辑
2. 在关联用户区域查看当前关联
3. 移除错误的用户 ID，添加正确的用户 ID
4. 点击保存，系统自动验证至少保留一个关联

**场景 3: 数据迁移后校验**

1. 打开学生列表窗体，查看"关联用户数"列
2. 点击列标题按关联用户数排序
3. 发现关联用户数为 0 的记录，双击修复

**场景 4: 查询某用户下的所有学生**

1. 打开关系管理窗体，切换到"按用户查询"模式
2. 输入用户 ID，点击查询
3. 查看该用户关联的所有学生列表

---

## 8. 文档历史

| 版本 | 日期 | 作者 | 变更 |
|---------|------|--------|---------|
| 1.0 | 2026-04-26 | 架构团队 | 初始设计文档 |
| 1.1 | 2026-04-26 | 架构团队 | 学生档案表移除 CurrentScore 和 Level 字段 |
| 1.2 | 2026-04-26 | 架构团队 | 引入学生用户关联表及多对多归属关系，用户ID来源于 QuantumZhou.Identity |
