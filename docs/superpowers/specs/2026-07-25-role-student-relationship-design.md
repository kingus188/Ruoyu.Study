# 角色-学生关系管理统一设计

> **迁出说明（2026-09-24）**：本文中的 `src/admin_portal` / `admin_portal` 路径已随 Admin Portal 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)（[ADR-0010](../../../docs/adr/0010-extract-ruoyu-admin.md)），在本仓库已不存在。本文保留原始描述作为历史记录，不作为当前运行手册使用。


> 日期：2026-07-25
> 状态：已确认

## 1. 背景与问题

### 1.1 现状

Ruoyu.Study 系统有 3 种角色账号：普通用户、教师、助教。学生是信息载体，不是登录角色。

当前 admin portal 中，各角色管理页面与学生关系的处理能力不一致：

| 角色 | admin 前端管理能力 | 后端关联存储 |
|------|-------------------|-------------|
| 普通用户 ↔ 学生 | 学生页面有"关联账户"UI | `student_user_mapping`（student 服务） |
| 教师 ↔ 学生 | **教师页面完全没有入口** | `student_user_mapping`（student 服务） |
| 助教 ↔ 学生 | 助教页面有 Drawer | `assistant_students`（assistant_portal） |

### 1.2 核心问题

1. **前端管理入口不一致**：教师页面无法管理关联学生，助教和学生页面各自实现方式不同
2. **后端存储不统一**：教师/普通用户走 `student_user_mapping`（按 Identity 账户关联），助教走独立的 `assistant_students` 表（按助教实体 ID 关联），两套机制做同一件事
3. **概念混乱**：助教本质上也是 Identity 账户，完全可以通过 `student_user_mapping` 关联学生，不需要单独的关联表

### 1.3 设计目标

- 统一后端存储：所有角色-学生关系通过 `student_user_mapping` 管理
- 统一前端体验：教师/助教页面共享同一套关联学生 Drawer 组件
- 最小改动：复用已有的 `IStudentHttpClient` API，不新建数据访问层

## 2. 数据模型

### 2.1 统一后的关联模型

```
所有角色（普通用户/教师/助教）
    │
    │  本质都是 Identity 账户（userId）
    ▼
student_user_mapping（student 服务）
    │  student_id + user_id（复合主键）
    │  is_default（默认学生标记）
    ▼
student_profile（学生档案）
```

### 2.2 废弃 `assistant_students`

- assistant_portal 启动时自动 DROP `assistant_students` 表
- 不迁移数据（该表数据可通过 `student_user_mapping` 重建）

### 2.3 `student_user_mapping` 表结构（已有，不变）

```sql
CREATE TABLE student_user_mapping (
    student_id uuid NOT NULL,
    user_id character varying(36) NOT NULL,
    is_default boolean NOT NULL DEFAULT false,
    CONSTRAINT PK_student_user_mapping PRIMARY KEY (student_id, user_id),
    CONSTRAINT FK_student_user_mapping_student_profile_student_id
        FOREIGN KEY (student_id) REFERENCES student_profile(id) ON DELETE CASCADE
);
CREATE INDEX IX_student_user_mapping_user_id ON student_user_mapping (user_id);
```

## 3. 后端 API 设计

### 3.1 teacher_portal 新增

在 `AdminController` 中新增（注入已有的 `IStudentHttpClient`）：

| 端点 | 方法 | 底层调用 |
|------|------|---------|
| `/api/admin/teachers/{userId}/students` | GET | `IStudentHttpClient.GetStudentsByIdentityAccountIdAsync(userId)` |
| `/api/admin/teachers/{userId}/students/{studentId}` | POST | `IStudentHttpClient.LinkIdentityAccountToStudentAsync(studentId, userId)` |
| `/api/admin/teachers/{userId}/students/{studentId}` | DELETE | `IStudentHttpClient.UnlinkIdentityAccountFromStudentAsync(studentId, userId)` |

**校验**：
- 操作前校验 `userId` 对应账户确实是教师（`TeacherDbService.IsTeacherByUserId`）
- 学生至少保留 1 个关联账户的约束由 student 服务保证

### 3.2 assistant_portal 改造

修改 `AdminController` 中已有的学生关联 endpoint，从查本地 `assistant_students` 表改为调 `IStudentHttpClient`：

| 端点 | 原实现 | 新实现 |
|------|--------|--------|
| `GET /api/admin/assistants/{userId}/students` | 查 `assistant_students` 表 | `IStudentHttpClient.GetStudentsByIdentityAccountIdAsync(userId)` |
| `POST /api/admin/assistants/{userId}/students/{studentId}` | 插入 `assistant_students` | `IStudentHttpClient.LinkIdentityAccountToStudentAsync(studentId, userId)` |
| `DELETE /api/admin/assistants/{userId}/students/{studentId}` | 删除 `assistant_students` | `IStudentHttpClient.UnlinkIdentityAccountFromStudentAsync(studentId, userId)` |

**启动清理**：在 `Program.cs` 启动时执行 `DROP TABLE IF EXISTS assistant_students`。

**校验**：操作前校验 `userId` 对应账户确实是助教。

### 3.3 admin_portal 后端

新增代理路由，转发到对应服务：

| admin 端点 | 代理目标 |
|------------|---------|
| `/api/admin/teachers/{userId}/students/*` | teacher_portal `:5004` |
| `/api/admin/assistants/{userId}/students/*` | assistant_portal `:5021` |

### 3.4 已有能力（不新建）

- `IStudentHttpClient` 已实现所有需要的学生关联方法
- teacher_portal 和 assistant_portal 已通过 `AddStudentHttpClient` 注册 `IStudentHttpClient`
- student 服务的 `student_user_mapping` 相关 API 已完整（Link/Unlink/GetByAccount/GetByStudent/SetDefault）

## 4. 前端设计

### 4.1 共享组件 `StudentAssociationDrawer.vue`

**路径**：`src/admin_portal/frontend/src/components/StudentAssociationDrawer.vue`

**Props**：
```typescript
interface Props {
  userId: string              // 教师/助教的 userId
  role: 'teacher' | 'assistant'  // 角色（决定 API 路由）
  visible: boolean            // v-model 控制显示
}
```

**内部状态与交互**：
- 已关联学生列表（调用 `getStudents`）
- 学生搜索框（复用 `studentAdminClient.getStudents({name})`）
- 可添加学生列表（搜索结果减去已关联）
- 添加/移除操作（调用 `addStudent` / `removeStudent`）

**UI 结构**（与现有助教 Drawer 一致）：
- 头部：标题 + 关联人数 + 关闭按钮
- 搜索区：学生姓名搜索输入框
- 已关联学生 section：chip 列表（头像 + 姓名 + 年级 + 移除按钮）
- 添加学生 section：可添加 chip 列表（头像 + 姓名 + 年级 + 添加按钮）
- 底部：完成按钮

### 4.2 新增前端 API 层 `studentAssociationApi.ts`

**路径**：`src/admin_portal/frontend/src/services/studentAssociationApi.ts`

```typescript
class StudentAssociationApiClient {
  // 获取某用户的学生列表
  async getStudents(userId: string, role: 'teacher' | 'assistant'): Promise<string[]>
  // 添加学生关联
  async addStudent(userId: string, studentId: string, role: 'teacher' | 'assistant'): Promise<void>
  // 移除学生关联
  async removeStudent(userId: string, studentId: string, role: 'teacher' | 'assistant'): Promise<void>
}
```

内部根据 `role` 选择调用 teacher 或 assistant 的 admin API。

### 4.3 各页面改造

#### 教师管理页面（`TeacherView.vue`）

- 表格新增「关联学生」列
  - 显示关联人数 + "管理"按钮
  - 人数为 0 时灰色显示
- 点击"管理"打开 `StudentAssociationDrawer`
- 新增 state：`teacherStudentCounts`（记录每个教师的学生数，初始加载时批量获取）

#### 助教管理页面（`AssistantView.vue`）

- 将内联的 Drawer 模板代码替换为 `<StudentAssociationDrawer>` 组件
- 保留现有的 `openStudentsDrawer` / `closeStudentsDrawer` 逻辑，但内部调用改为走 `studentAssociationApi`
- 行为与改造前完全一致，仅代码复用

#### 学生管理页面（`StudentView.vue`）

- 保留现有"关联账户"功能不变
- 底层已是 `student_user_mapping`，无需改动
- 后续可选统一为 Drawer 风格（不在本次范围）

## 5. 错误处理

| 场景 | 处理方式 |
|------|---------|
| 学生不存在 | 后端返回 404，前端 ElMessage 提示"学生不存在" |
| 关联已存在 | `LinkUserAsync` 幂等，视为成功 |
| 学生只剩 1 个关联账户 | student 服务拒绝删除，返回 400，前端提示"学生至少需要保留一个关联账户" |
| 用户不是目标角色 | teacher/assistant 各自校验，返回 404 |
| 网络错误 | 前端 catch 后 ElMessage 提示 |

## 6. 改动范围汇总

### 后端

| 项目 | 改动文件 | 改动类型 |
|------|---------|---------|
| teacher_portal | `AdminController.cs` | 新增 3 个 endpoint |
| teacher_portal | `Program.cs`（可选） | 如有需要添加权限策略 |
| assistant_portal | `AdminController.cs` | 修改 3 个 endpoint 实现 |
| assistant_portal | `Program.cs` | 启动时 DROP `assistant_students` |
| assistant_portal | `AssistantStudent.cs`（实体） | 可标记为 `[Obsolete]` 或删除 |
| assistant_portal | `AssistantDbContext.cs` | 移除 `AssistantStudents` DbSet |
| admin_portal | 代理配置 | 新增教师/助教学生关联路由代理 |

### 前端

| 项目 | 改动文件 | 改动类型 |
|------|---------|---------|
| admin_portal | `components/StudentAssociationDrawer.vue` | **新增**共享组件 |
| admin_portal | `services/studentAssociationApi.ts` | **新增** API 层 |
| admin_portal | `views/TeacherView.vue` | 新增关联学生列 + Drawer 集成 |
| admin_portal | `views/AssistantView.vue` | 内联 Drawer 替换为共享组件 |

### 不改动的

- student 服务（`student_user_mapping` 及相关 API 已满足需求）
- `IStudentHttpClient`（已有方法足够）
- 学生管理页面（已正常工作）

## 7. 实施顺序建议

1. **后端 teacher_portal**：新增 3 个 endpoint（底层调 `IStudentHttpClient`）
2. **后端 assistant_portal**：修改 3 个 endpoint + 启动 DROP 表
3. **前端共享组件**：从助教页面提取 `StudentAssociationDrawer.vue`
4. **前端 API 层**：新增 `studentAssociationApi.ts`
5. **前端教师页面**：集成关联学生列 + Drawer
6. **前端助教页面**：替换内联 Drawer 为共享组件
7. **admin_portal 后端代理**：新增路由转发配置
