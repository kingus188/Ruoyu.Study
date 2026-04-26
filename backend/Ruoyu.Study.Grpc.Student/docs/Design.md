# 学生学习 gRPC 服务 - 设计文档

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

### 2.2 打卡 (Check-In)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| StudentId | string | 最大 36 字符, 必填 | 学生引用 |
| Date | string | 最大 10 字符, 必填 | 打卡日期 (yyyy-MM-dd) |
| IsCompleted | bool | | 是否所有项目都已完成 |
| CreatedAt | DateTime | | 记录创建时间戳 |

**唯一约束**: (StudentId, Date)

### 2.3 打卡项目 (Check-In Item)

| 字段 | 类型 | 约束 | 描述 |
|-------|------|-------------|-------------|
| Id | GUID | 主键 | 唯一标识符 |
| CheckInId | GUID | 外键 | 打卡记录引用 |
| Type | int | | 项目类型 (0=单词拼写, 1=中文意思, 2=原文背诵) |
| IsCompleted | bool | | 该项目是否已完成 |
| CompletedAt | DateTime? | | 完成时间戳 |

### 2.4 实体关系

- 一个学生档案可以有多个打卡记录（一对多）
- 一个打卡记录包含三个打卡项目（一对多，级联删除）

---

## 3. gRPC 服务契约设计

### 3.1 服务定义

```protobuf
service StudentLearningGrpcService {
  rpc CreateStudentProfile(CreateStudentProfileRequest) returns (StudentProfileDto);
  rpc UpdateStudentProfile(UpdateStudentProfileRequest) returns (BoolResponse);
  rpc GetStudentProfile(IdRequest) returns (StudentProfileDto);
  rpc GetStudentLevel(GetStudentLevelRequest) returns (StudentLevelResponse);

  rpc CreateDailyCheckIn(CreateDailyCheckInRequest) returns (DailyCheckInDto);
  rpc CompleteCheckIn(CompleteCheckInRequest) returns (BoolResponse);
  rpc GetConsecutiveDays(IdRequest) returns (ConsecutiveDaysResponse);
  rpc GetCheckInCalendar(GetCheckInCalendarRequest) returns (CheckInCalendarResponse);
  rpc GetTodayCheckInStatus(IdRequest) returns (TodayCheckInStatusResponse);

  rpc GetLearningStats(IdRequest) returns (LearningStatsResponse);
}
```

### 3.2 枚举定义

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
  - 使用有效数据创建档案
  - 通过 ID 查询档案
  - 更新档案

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

## 7. 文档历史

| 版本 | 日期 | 作者 | 变更 |
|---------|------|--------|---------|
| 1.0 | 2026-04-26 | 架构团队 | 初始设计文档 |
| 1.1 | 2026-04-26 | 架构团队 | 学生档案表移除 CurrentScore 和 Level 字段 |
