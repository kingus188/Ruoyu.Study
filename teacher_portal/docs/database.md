# Teacher Portal 数据库文档

## 概述

Teacher Portal 使用 Entity Framework Core 作为 ORM，支持 SQLite（开发）和 PostgreSQL（生产）两种数据库。

**数据库名**: `ruoyu_teacher`

---

## 目录

1. [表结构](#表结构)
2. [实体关系](#实体关系)
3. [数据库迁移](#数据库迁移)

---

## 表结构

### teacher_accounts

教师账号表，存储教师的基本信息。

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| id | BIGINT | PRIMARY KEY, AUTO INCREMENT | 主键 |
| user_id | VARCHAR(255) | UNIQUE, NULLABLE | Identity Service 用户ID |
| phone | VARCHAR(20) | UNIQUE, NOT NULL | 手机号 |
| username | VARCHAR(255) | NULLABLE | 用户名 |
| created_at | TIMESTAMPTZ | NOT NULL, DEFAULT CURRENT_TIMESTAMP | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL, DEFAULT CURRENT_TIMESTAMP | 更新时间 |

**索引**:
- `IX_teacher_accounts_phone`: 唯一索引
- `IX_teacher_accounts_user_id`: 唯一索引（user_id 非空时）

---

### teacher_subjects

教师科目表，存储教师教授的科目。

| 列名 | 类型 | 约束 | 说明 |
|------|------|------|------|
| id | BIGINT | PRIMARY KEY, AUTO INCREMENT | 主键 |
| teacher_id | BIGINT | NOT NULL, FOREIGN KEY | 教师账号ID，关联 teacher_accounts.id |
| subject | INT | NOT NULL | 科目代码 |
| created_at | TIMESTAMPTZ | NOT NULL, DEFAULT CURRENT_TIMESTAMP | 创建时间 |

**索引**:
- `IX_teacher_subjects_teacher_id_subject`: 唯一索引

**外键**:
- `FK_teacher_subjects_teacher_accounts_teacher_id`: 级联删除

---

## 实体关系

```
teacher_accounts (1) ----< (N) teacher_subjects
```

- 一个教师可以有多个科目
- 删除教师时，其科目记录也会被级联删除

---

## 科目代码

| 代码 | 名称 |
|------|------|
| 1 | 语文 |
| 2 | 数学 |
| 3 | 英语 |
| 4 | 物理 |
| 5 | 化学 |
| 6 | 生物 |
| 7 | 历史 |
| 8 | 地理 |
| 9 | 政治 |

---

## 数据库迁移

### 迁移文件

项目包含以下 EF Core 迁移：

1. **InitialCreate** (`20260505102310_InitialCreate.cs`): 初始数据库结构
2. **AddTeacherSubjectField** (`20260509110000_AddTeacherSubjectField.cs`): 添加教师科目字段
3. **AddTeacherSubjectsTable** (`20260511000000_AddTeacherSubjectsTable.cs`): 创建 teacher_subjects 表

### 应用迁移

#### 开发环境（SQLite）

```bash
cd backend
dotnet ef database update
```

#### 生产环境（PostgreSQL）

1. 修改 `appsettings.json` 中的连接字符串：

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=ruoyu_teacher;Username=postgres;Password=yourpassword"
  }
}
```

2. 应用迁移：

```bash
cd backend
dotnet ef database update
```

### 创建新迁移

```bash
cd backend
dotnet ef migrations add MigrationName
```

### 回滚迁移

```bash
cd backend
dotnet ef database update PreviousMigrationName
```

---

## 数据库初始化

应用启动时会自动执行数据库初始化，包括：
- 自动应用待处理的迁移
- 创建数据库（如果不存在）

初始化代码位于 `Program.cs`：

```csharp
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TeacherDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await DatabaseInitializer.InitializeAsync(db, logger);
}
```

---

## ER 图

```
+-------------------+         +-------------------+
|  teacher_accounts |         |  teacher_subjects |
+-------------------+         +-------------------+
| id (PK)           |<--------| id (PK)           |
| user_id (UK)      | 1     N | teacher_id (FK)   |
| phone (UK)        |         | subject           |
| username          |         | created_at        |
| created_at        |         +-------------------+
| updated_at        |
+-------------------+
```

---

## 注意事项

1. **user_id 可以为 null**: 允许先通过手机号创建教师账号，后续再绑定到 Identity Service 用户
2. **科目唯一性**: 同一个教师不能重复添加同一科目
3. **级联删除**: 删除教师账号时，其关联的科目记录会自动删除
4. **时区**: 所有时间字段使用 `TIMESTAMPTZ` 类型，存储带时区的时间
