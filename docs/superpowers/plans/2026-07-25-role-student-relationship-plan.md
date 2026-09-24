# 角色-学生关系管理统一实施计划

> **迁出说明（2026-09-24）**：本文中的 `src/admin_portal` / `admin_portal` 路径已随 Admin Portal 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)（[ADR-0010](../../../docs/adr/0010-extract-ruoyu-admin.md)），在本仓库已不存在。本文保留原始描述作为历史记录，不作为当前运行手册使用。


> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 统一 admin portal 中教师/助教管理页面的「关联学生」能力，所有角色通过 `student_user_mapping` 管理学生关系，前端共享同一套 Drawer 组件。

**Architecture:** teacher_portal 新增 3 个 admin endpoint 调用已有的 `IStudentHttpClient` 管理教师-学生关系；assistant_portal 改造现有 3 个 endpoint 从查本地 `assistant_students` 表改为调 `IStudentHttpClient`（统一到 `student_user_mapping`），启动时 DROP `assistant_students` 表；前端从助教页面提取共享 `StudentAssociationDrawer.vue` 组件，教师页面新增关联学生入口，助教页面复用该组件。

**Tech Stack:** .NET 8 / ASP.NET Core / EF Core 8 / PostgreSQL / Vue 3.5 / TypeScript / Vite / Element Plus

## Global Constraints

- 后端使用文件作用域命名空间，移除未用 `using`
- 异步方法加 `Async` 后缀
- 注释/日志/异常消息用英文
- 前端保持 TypeScript 类型完整，避免 `any`
- 不引入新依赖
- 每个任务独立可测试，完成后提交
- 复用已有的 `IStudentHttpClient`（`GetStudentsByIdentityAccountIdAsync`、`LinkIdentityAccountToStudentAsync`、`UnlinkIdentityAccountFromStudentAsync`）
- admin portal 已有 `TeacherPortalProxyMiddleware` 和 `AssistantPortalProxyMiddleware`，前端通过 `/api/teacher-portal/*` 和 `/api/assistant-portal/*` 路由访问

---

## File Structure

### 后端改动

| 文件 | 改动类型 | 职责 |
|------|---------|------|
| `src/teacher_portal/backend/TeacherWebApi/Controllers/AdminController.cs` | Modify | 注入 `IStudentHttpClient`，新增 3 个学生关联 endpoint |
| `src/assistant_portal/backend/AssistantWebApi/Controllers/AdminController.cs` | Modify | 注入 `IStudentHttpClient`，改造 3 个学生关联 endpoint |
| `src/assistant_portal/backend/AssistantWebApi/Database/AssistantDbContext.cs` | Modify | 移除 `AssistantStudents` DbSet |
| `src/assistant_portal/backend/AssistantWebApi/Database/Entity/AssistantStudent.cs` | Delete | 删除实体文件 |
| `src/assistant_portal/backend/AssistantWebApi/Database/AssistantDbService.cs` | Modify | 移除学生关联相关方法 |
| `src/assistant_portal/backend/AssistantWebApi/Program.cs` | Modify | 启动时 DROP `assistant_students` 表 |

### 前端改动

| 文件 | 改动类型 | 职责 |
|------|---------|------|
| `src/admin_portal/frontend/src/components/StudentAssociationDrawer.vue` | Create | 共享的学生关联管理 Drawer 组件 |
| `src/admin_portal/frontend/src/services/studentAssociationApi.ts` | Create | 统一的学生关联 API 封装 |
| `src/admin_portal/frontend/src/views/TeacherView.vue` | Modify | 新增「关联学生」列 + Drawer 集成 |
| `src/admin_portal/frontend/src/views/AssistantView.vue` | Modify | 内联 Drawer 替换为共享组件 |

---

## Task 1: teacher_portal 新增教师-学生关联 API

**Files:**
- Modify: `src/teacher_portal/backend/TeacherWebApi/Controllers/AdminController.cs`

**Interfaces:**
- Consumes: `IStudentHttpClient`（已通过 `AddStudentHttpClient` 注册）
- Produces: 3 个 admin endpoint（GET/POST/DELETE teachers/{userId}/students）

- [ ] **Step 1: 在 `AdminController` 构造函数中注入 `IStudentHttpClient`**

修改 `AdminController` 的构造函数和字段：

```csharp
using Ruoyu.Study.MistakeBff.HttpClients;

// 新增字段
private readonly IStudentHttpClient _studentClient;

// 构造函数新增参数
public AdminController(
    TeacherDbService teacherDb,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<AdminController> logger,
    IStudentHttpClient studentClient)
{
    _teacherDb = teacherDb;
    _httpClientFactory = httpClientFactory;
    _configuration = configuration;
    _logger = logger;
    _studentClient = studentClient;
}
```

- [ ] **Step 2: 在 `AdminController` 末尾（`available-subjects` endpoint 之后）新增 3 个学生关联 endpoint**

```csharp
[HttpGet("teachers/{userId}/students")]
public async Task<IActionResult> GetTeacherStudents(string userId)
{
    if (!_teacherDb.IsTeacherByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not a teacher" });
    }

    var result = await _studentClient.GetStudentsByIdentityAccountIdAsync(userId);
    return Ok(new { success = true, data = result.Students.Select(s => s.Id) });
}

[HttpPost("teachers/{userId}/students/{studentId}")]
public async Task<IActionResult> AddTeacherStudent(string userId, string studentId)
{
    if (!_teacherDb.IsTeacherByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not a teacher" });
    }

    try
    {
        await _studentClient.LinkIdentityAccountToStudentAsync(studentId, userId);
        _logger.LogInformation("Teacher student added: UserId={UserId}, StudentId={StudentId}", userId, studentId);
        return Ok(new { success = true });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Ok(new { success = false, message = "Student not found or already linked" });
    }
}

[HttpDelete("teachers/{userId}/students/{studentId}")]
public async Task<IActionResult> RemoveTeacherStudent(string userId, string studentId)
{
    if (!_teacherDb.IsTeacherByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not a teacher" });
    }

    try
    {
        await _studentClient.UnlinkIdentityAccountFromStudentAsync(studentId, userId);
        _logger.LogInformation("Teacher student removed: UserId={UserId}, StudentId={StudentId}", userId, studentId);
        return Ok(new { success = true });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest)
    {
        return Ok(new { success = false, message = "Student must have at least one linked account" });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Ok(new { success = false, message = "Association not found" });
    }
}
```

- [ ] **Step 3: 编译验证**

Run: `cd src/teacher_portal && dotnet build TeacherWebApi --configuration Release`
Expected: Build succeeds

- [ ] **Step 4: 提交**

```bash
cd src/teacher_portal
git add TeacherWebApi/Controllers/AdminController.cs
git commit -m "feat: add teacher-student association admin API"
```

---

## Task 2: assistant_portal 改造学生关联 API + 清理 `assistant_students`

**Files:**
- Modify: `src/assistant_portal/backend/AssistantWebApi/Controllers/AdminController.cs`
- Modify: `src/assistant_portal/backend/AssistantWebApi/Database/AssistantDbContext.cs`
- Modify: `src/assistant_portal/backend/AssistantWebApi/Database/AssistantDbService.cs`
- Modify: `src/assistant_portal/backend/AssistantWebApi/Program.cs`
- Delete: `src/assistant_portal/backend/AssistantWebApi/Database/Entity/AssistantStudent.cs`

**Interfaces:**
- Consumes: `IStudentHttpClient`（已通过 `AddStudentHttpClient` 注册）
- Produces: 改造后的 3 个 endpoint（不再依赖本地 `assistant_students` 表）

- [ ] **Step 1: 删除 `AssistantStudent.cs` 实体文件**

```bash
rm src/assistant_portal/backend/AssistantWebApi/Database/Entity/AssistantStudent.cs
```

- [ ] **Step 2: 在 `AssistantDbContext.cs` 中移除 `AssistantStudents` DbSet**

```csharp
// 删除这行
public DbSet<AssistantStudent> AssistantStudents => Set<AssistantStudent>();
```

- [ ] **Step 3: 在 `AssistantDbService.cs` 中移除学生关联相关方法**

删除以下方法（如果存在的话）：
- `GetStudentsByUserId`
- `SetStudentsByUserId`
- `AddStudentByUserId`
- `RemoveStudentByUserId`

- [ ] **Step 4: 在 `AdminController` 构造函数中注入 `IStudentHttpClient`**

```csharp
using Ruoyu.Study.MistakeBff.HttpClients;

private readonly IStudentHttpClient _studentClient;

public AdminController(
    AssistantDbService assistantDb,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<AssistantController> logger,
    IStudentHttpClient studentClient)
{
    _assistantDb = assistantDb;
    _httpClientFactory = httpClientFactory;
    _configuration = configuration;
    _logger = logger;
    _studentClient = studentClient;
}
```

- [ ] **Step 5: 改造 3 个学生关联 endpoint**

替换 `AdminController` 中现有的 `GetAssistantStudents`、`AddAssistantStudent`、`RemoveAssistantStudent`：

```csharp
[HttpGet("assistants/{userId}/students")]
public async Task<IActionResult> GetAssistantStudents(string userId)
{
    if (!_assistantDb.IsAssistantByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not an assistant" });
    }

    var result = await _studentClient.GetStudentsByIdentityAccountIdAsync(userId);
    return Ok(new { success = true, data = result.Students.Select(s => s.Id) });
}

[HttpPost("assistants/{userId}/students/{studentId}")]
public async Task<IActionResult> AddAssistantStudent(string userId, string studentId)
{
    if (!_assistantDb.IsAssistantByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not an assistant" });
    }

    try
    {
        await _studentClient.LinkIdentityAccountToStudentAsync(studentId, userId);
        _logger.LogInformation("Assistant student added: UserId={UserId}, StudentId={StudentId}", userId, studentId);
        return Ok(new { success = true });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Ok(new { success = false, message = "Student not found or already linked" });
    }
}

[HttpDelete("assistants/{userId}/students/{studentId}")]
public async Task<IActionResult> RemoveAssistantStudent(string userId, string studentId)
{
    if (!_assistantDb.IsAssistantByUserId(userId))
    {
        return Ok(new { success = false, message = "User is not an assistant" });
    }

    try
    {
        await _studentClient.UnlinkIdentityAccountFromStudentAsync(studentId, userId);
        _logger.LogInformation("Assistant student removed: UserId={UserId}, StudentId={StudentId}", userId, studentId);
        return Ok(new { success = true });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest)
    {
        return Ok(new { success = false, message = "Student must have at least one linked account" });
    }
    catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
    {
        return Ok(new { success = false, message = "Association not found" });
    }
}
```

同时删除不再使用的 `SetAssistantStudentsRequest` 模型（如果无其他引用）。

- [ ] **Step 6: 在 `Program.cs` 启动时 DROP `assistant_students` 表**

在 `DatabaseInitializer.InitializeAsync` 调用之后、`app.UseCors()` 之前，添加：

```csharp
// Clean up deprecated assistant_students table (unified to student_user_mapping)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
    await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS assistant_students");
    app.Logger.LogInformation("Dropped deprecated assistant_students table");
}
```

- [ ] **Step 7: 编译验证**

Run: `cd src/assistant_portal && dotnet build AssistantWebApi --configuration Release`
Expected: Build succeeds

- [ ] **Step 8: 提交**

```bash
cd src/assistant_portal
git add .
git commit -m "refactor: unify assistant-student association to student_user_mapping"
```

---

## Task 3: 前端 — 新增 `studentAssociationApi.ts`

**Files:**
- Create: `src/admin_portal/frontend/src/services/studentAssociationApi.ts`

**Interfaces:**
- Consumes: `httpClient`（已有的 axios 封装）
- Produces: `studentAssociationClient`（单例，供 TeacherView 和 AssistantView 使用）

- [ ] **Step 1: 创建 `studentAssociationApi.ts`**

```typescript
import httpClient from './httpClient'

class StudentAssociationApiClient {
  /**
   * 获取某教师/助教关联的学生 ID 列表
   */
  async getStudents(userId: string, role: 'teacher' | 'assistant'): Promise<string[]> {
    const prefix = role === 'teacher' ? 'teacher-portal' : 'assistant-portal'
    const resource = role === 'teacher' ? 'teachers' : 'assistants'
    const response = await httpClient.get<{ success: boolean; data: string[] }>(
      `/api/${prefix}/admin/${resource}/${encodeURIComponent(userId)}/students`
    )
    return response.data.data
  }

  /**
   * 为教师/助教添加学生关联
   */
  async addStudent(userId: string, studentId: string, role: 'teacher' | 'assistant'): Promise<void> {
    const prefix = role === 'teacher' ? 'teacher-portal' : 'assistant-portal'
    const resource = role === 'teacher' ? 'teachers' : 'assistants'
    await httpClient.post(
      `/api/${prefix}/admin/${resource}/${encodeURIComponent(userId)}/students/${encodeURIComponent(studentId)}`
    )
  }

  /**
   * 移除教师/助教的学生关联
   */
  async removeStudent(userId: string, studentId: string, role: 'teacher' | 'assistant'): Promise<void> {
    const prefix = role === 'teacher' ? 'teacher-portal' : 'assistant-portal'
    const resource = role === 'teacher' ? 'teachers' : 'assistants'
    await httpClient.delete(
      `/api/${prefix}/admin/${resource}/${encodeURIComponent(userId)}/students/${encodeURIComponent(studentId)}`
    )
  }
}

export const studentAssociationClient = new StudentAssociationApiClient()
export default studentAssociationClient
```

- [ ] **Step 2: 提交**

```bash
git add src/admin_portal/frontend/src/services/studentAssociationApi.ts
git commit -m "feat: add studentAssociationApi for unified student association management"
```

---

## Task 4: 前端 — 提取共享 `StudentAssociationDrawer.vue` 组件

**Files:**
- Create: `src/admin_portal/frontend/src/components/StudentAssociationDrawer.vue`

**Interfaces:**
- Consumes: `studentAssociationClient`（Task 3）、`studentAdminClient`（已有，用于搜索学生）
- Produces: `<StudentAssociationDrawer>` 组件（供 TeacherView 和 AssistantView 使用）

- [ ] **Step 1: 从 `AssistantView.vue` 提取 Drawer 模板和逻辑**

创建 `StudentAssociationDrawer.vue`，基于助教页面现有的 Drawer 实现，参数化 `userId` 和 `role`：

```vue
<template>
  <div v-if="visible" class="drawer-overlay" @click.self="close"></div>
  <div v-if="visible" class="drawer">
    <div class="drawer-header">
      <div>
        <div class="drawer-title">管理关联学生{{ displayName ? ' - ' + displayName : '' }}</div>
        <div class="drawer-subtitle">当前关联 {{ currentStudentIds.length }} 名学生</div>
      </div>
      <button class="drawer-close" @click="close" title="关闭">
        <!-- X icon -->
      </button>
    </div>

    <div class="drawer-search">
      <input
        v-model="searchKeyword"
        class="drawer-search-input"
        placeholder="搜索学生姓名..."
        @input="searchStudents"
      />
    </div>

    <div class="drawer-body">
      <!-- 已关联学生 -->
      <div class="drawer-section">
        <div class="drawer-section-title">
          已关联学生 <span class="count">{{ currentStudentIds.length }}</span>
        </div>
        <div v-if="loading" class="drawer-loading">加载中...</div>
        <div v-else-if="currentStudentDetails.length === 0" class="drawer-empty">暂无关联学生</div>
        <template v-else>
          <div v-for="s in currentStudentDetails" :key="s.id" class="student-chip linked">
            <!-- 学生信息 + 移除按钮 -->
            <button @click="handleRemove(s.id)">移除</button>
          </div>
        </template>
      </div>

      <!-- 添加学生 -->
      <div class="drawer-section">
        <div class="drawer-section-title">
          添加学生 <span v-if="searchResults.length > 0" class="count">{{ availableToAdd.length }}</span>
        </div>
        <div v-if="searching" class="drawer-loading">搜索中...</div>
        <div v-else-if="searchResults.length === 0" class="drawer-empty-hint">输入学生姓名搜索</div>
        <template v-else>
          <div v-for="s in availableToAdd" :key="s.id" class="student-chip addable">
            <!-- 学生信息 + 添加按钮 -->
            <button @click="handleAdd(s.id)">添加</button>
          </div>
        </template>
      </div>
    </div>

    <div class="drawer-footer">
      <button class="adm-btn adm-btn-primary" @click="close">完成</button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, watch } from 'vue'
import { ElMessage } from 'element-plus'
import { studentAssociationClient } from '../services/studentAssociationApi'
import { studentAdminClient, type StudentDto } from '../services/studentAdminApi'

const props = defineProps<{
  userId: string
  role: 'teacher' | 'assistant'
  visible: boolean
  displayName?: string
}>()

const emit = defineEmits<{
  (e: 'update:visible', value: boolean)
}>()

const currentStudentIds = ref<string[]>([])
const currentStudentDetails = ref<StudentDto[]>([])
const loading = ref(false)
const searchKeyword = ref('')
const searchResults = ref<StudentDto[]>([])
const searching = ref(false)

const availableToAdd = computed(() =>
  searchResults.value.filter(s => !currentStudentIds.value.includes(s.id))
)

async function loadStudents() {
  if (!props.userId) return
  loading.value = true
  try {
    currentStudentIds.value = await studentAssociationClient.getStudents(props.userId, props.role)
    // 逐个加载学生详情
    currentStudentDetails.value = []
    for (const sid of currentStudentIds.value) {
      try {
        const student = await studentAdminClient.getStudent(sid)
        currentStudentDetails.value.push(student)
      } catch {
        currentStudentDetails.value.push({ id: sid, name: '未知', grade: 0, identityAccountIds: [], createdAt: 0, updatedAt: 0 })
      }
    }
  } catch {
    ElMessage.error('加载学生列表失败')
  } finally {
    loading.value = false
  }
}

async function searchStudents() {
  if (!searchKeyword.value || searchKeyword.value.length < 1) {
    searchResults.value = []
    return
  }
  searching.value = true
  try {
    const result = await studentAdminClient.getStudents({ name: searchKeyword.value, page: 1, pageSize: 20 })
    searchResults.value = result.items
  } catch {
    ElMessage.error('搜索失败')
  } finally {
    searching.value = false
  }
}

async function handleAdd(studentId: string) {
  try {
    await studentAssociationClient.addStudent(props.userId, studentId, props.role)
    ElMessage.success('添加成功')
    await loadStudents()
  } catch {
    ElMessage.error('添加失败')
  }
}

async function handleRemove(studentId: string) {
  try {
    await studentAssociationClient.removeStudent(props.userId, studentId, props.role)
    ElMessage.success('移除成功')
    await loadStudents()
  } catch {
    ElMessage.error('移除失败')
  }
}

function close() {
  emit('update:visible', false)
  searchKeyword.value = ''
  searchResults.value = []
}

watch(() => props.visible, (val) => {
  if (val) loadStudents()
})
</script>

<style scoped>
/* 从 AssistantView.vue 提取 Drawer 相关样式 */
</style>
```

> **注意**：此组件的完整实现应从 `AssistantView.vue` 中提取现有的 Drawer 模板代码（包括所有图标、样式细节），参数化 `userId` 和 `role` 以支持复用。保留所有现有的交互逻辑（搜索、添加、移除、加载详情）。

- [ ] **Step 2: 提交**

```bash
git add src/admin_portal/frontend/src/components/StudentAssociationDrawer.vue
git commit -m "feat: extract StudentAssociationDrawer as shared component"
```

---

## Task 5: 前端 — 教师管理页面集成关联学生

**Files:**
- Modify: `src/admin_portal/frontend/src/views/TeacherView.vue`

**Interfaces:**
- Consumes: `StudentAssociationDrawer`（Task 4）、`studentAssociationClient`（Task 3）
- Produces: 教师页面新增「关联学生」列和管理入口

- [ ] **Step 1: 在 `TeacherView.vue` 的 `<script setup>` 中新增 state 和方法**

```typescript
import StudentAssociationDrawer from '../components/StudentAssociationDrawer.vue'

// 新增 state
const teacherStudentCounts = ref<Record<string, number>>({})
const showStudentsDrawer = ref(false)
const currentTeacherUserId = ref('')

// 加载学生数量
async function loadStudentCounts() {
  for (const t of teachers.value) {
    if (t.userId) {
      try {
        const studentIds = await studentAssociationClient.getStudents(t.userId, 'teacher')
        teacherStudentCounts.value[t.userId] = studentIds.length
      } catch {
        teacherStudentCounts.value[t.userId] = 0
      }
    }
  }
}

function getStudentCount(userId: string | null): number {
  if (!userId) return 0
  return teacherStudentCounts.value[userId] ?? 0
}

function openStudentsDrawer(t: TeacherAccountDto) {
  currentTeacherUserId.value = t.userId || ''
  showStudentsDrawer.value = true
}

// 在 onMounted 中调用
onMounted(async () => {
  await loadAvailableSubjects()
  await loadTeachers()
  await loadStudentCounts()
})
```

- [ ] **Step 2: 在表格 `<thead>` 中新增「关联学生」列（在「科目」列之后）**

```html
<th class="col-students">关联学生</th>
```

- [ ] **Step 3: 在表格 `<tbody>` 中「科目」列之后新增关联学生列的 `<td>`**

```html
<td>
  <span class="student-count" :class="{ zero: getStudentCount(t.userId) === 0 }">
    {{ getStudentCount(t.userId) }}人
    <button class="manage-btn" @click="openStudentsDrawer(t)">管理</button>
  </span>
</td>
```

- [ ] **Step 4: 在 `</template>` 末尾（`</div>` 之前）新增 Drawer 组件**

```html
<!-- Student Association Drawer -->
<StudentAssociationDrawer
  v-model:visible="showStudentsDrawer"
  :user-id="currentTeacherUserId"
  role="teacher"
/>
```

- [ ] **Step 5: 在 `<style scoped>` 中新增关联学生列的样式**

```css
.col-students { width: 160px; }

.student-count {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 3px 4px 3px 10px;
  border-radius: 6px;
  font-size: 12px;
  font-weight: 600;
  background: var(--adm-primary-bg);
  color: var(--adm-primary);
}
.student-count.zero {
  background: var(--adm-surface-subtle);
  color: var(--adm-text-muted);
}
.student-count .manage-btn {
  font-size: 11px;
  padding: 2px 8px;
  border-radius: 4px;
  background: rgba(59, 130, 246, 0.12);
  color: var(--adm-primary-dark, #1d4ed8);
  cursor: pointer;
  font-weight: 500;
  transition: all 0.1s;
  border: none;
}
.student-count .manage-btn:hover {
  background: var(--adm-primary);
  color: #fff;
}
```

- [ ] **Step 6: 验证**

Run: `cd src/admin_portal/frontend && npm run build`
Expected: Build succeeds

- [ ] **Step 7: 提交**

```bash
git add src/admin_portal/frontend/src/views/TeacherView.vue
git commit -m "feat: add student association management to teacher page"
```

---

## Task 6: 前端 — 助教页面复用共享组件

**Files:**
- Modify: `src/admin_portal/frontend/src/views/AssistantView.vue`

**Interfaces:**
- Consumes: `StudentAssociationDrawer`（Task 4）、`studentAssociationClient`（Task 3）
- Produces: 助教页面使用共享组件替代内联 Drawer

- [ ] **Step 1: 在 `AssistantView.vue` 中新增 import**

```typescript
import StudentAssociationDrawer from '../components/StudentAssociationDrawer.vue'
```

- [ ] **Step 2: 移除内联 Drawer 的 template 代码**

删除 `AssistantView.vue` 模板中 `<!-- Student Association Drawer -->` 段落（约第 237-321 行）。

- [ ] **Step 3: 在 `</template>` 末尾替换为共享组件**

```html
<StudentAssociationDrawer
  v-model:visible="showStudentsDrawer"
  :user-id="currentAssistant?.userId || ''"
  role="assistant"
  :display-name="currentAssistant ? getDisplayName(currentAssistant) : undefined"
/>
```

- [ ] **Step 4: 简化 script 中的 state**

移除 `AssistantView.vue` 中以下不再需要的 state（由共享组件内部管理）：
- `currentStudentDetails`、`loadingStudents`、`removingStudentId`、`addingStudentId`
- `studentSearchKeyword`、`studentSearchResults`、`searchingStudents`

保留以下 state 和函数（用于控制 Drawer 显隐和加载计数）：
- `showStudentsDrawer`、`currentAssistant`
- `openStudentsDrawer`、`closeStudentsDrawer`
- `assistantStudentCounts`、`loadStudentCounts`、`getStudentCount`

- [ ] **Step 5: 验证**

Run: `cd src/admin_portal/frontend && npm run build`
Expected: Build succeeds

- [ ] **Step 6: 提交**

```bash
git add src/admin_portal/frontend/src/views/AssistantView.vue
git commit -m "refactor: reuse StudentAssociationDrawer in assistant page"
```

---

## Self-Review

**Spec coverage:**

| Spec requirement | Task |
|-----------------|------|
| 统一后端存储到 `student_user_mapping` | Task 2（assistant 废弃 assistant_students） |
| teacher_portal 新增 3 个 admin endpoint | Task 1 |
| assistant_portal 改造 3 个 endpoint | Task 2 |
| 前端共享 Drawer 组件 | Task 4 |
| 教师页面新增关联学生入口 | Task 5 |
| 助教页面复用共享组件 | Task 6 |
| 学生页面保留现有 | 无改动（符合 spec） |
| 启动 DROP assistant_students | Task 2 Step 6 |

**Placeholder scan:** 无 TBD/TODO ✅

**Type consistency:** `studentAssociationClient.getStudents/addStudent/removeStudent` 在 Task 3 定义，Task 4/5/6 使用，签名一致 ✅

---

## Execution Handoff

Plan complete and saved to `docs/superpowers/plans/2026-07-25-role-student-relationship-plan.md`. Two execution options:

**1. Subagent-Driven (recommended)** - I dispatch a fresh subagent per task, review between tasks, fast iteration

**2. Inline Execution** - Execute tasks in this session using executing-plans, batch execution with checkpoints

**Which approach?**