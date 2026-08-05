# 词汇服务前端 + 自包含部署设计文档

> 历史文档：该服务已于 2026-08-05 迁出为 [Lexarbor](https://github.com/philfanzhou/Lexarbor)。下列路径和命令仅描述迁出前的实现，不可作为当前 Ruoyu.Study 运行手册。

## 背景与目标

`ruoyu.vocabulary` 服务的后端已完整（编译通过、48 个测试全过、16 个 HTTP 端点），但**缺少前端管理页面**，且未按姊妹服务的"服务自包含"模式构建为独立 Docker 镜像。

本次变更目标：
- 补齐前端管理页面，**初期支持教材管理和单个单词导入**
- 参照 `ruoyu.doclibrary` 模式，前端构建到 `wwwroot`，后端托管静态文件，三阶段 Dockerfile 构建为单一镜像
- 按调用者拆分 API 路由前缀：外部业务系统 → `/api`，管理后台 → `/admin`

## 现状

### 后端（已完成，无需改动业务逻辑）

| 层 | 状态 |
|---|---|
| Domain | 3 个 Model、2 个 DomainService、Repository 接口、BookCategories |
| Database | Entity、DbContext、Repository 实现（Mapster）、UnitOfWork、DatabaseInitializer（原生 SQL 建表） |
| Service | 16 个 HTTP 端点、DTO、Mapster Convertor、统一响应信封 |
| Host | Program.cs（Consul + Serilog + PostgreSQL + Kestrel:5008） |
| 测试 | 48 个测试全过（Domain.Tests 39 + Service.Tests 9） |

数据模型已支持"同词不同教材不同释义"：
- `Vocabulary`（单词）← `VocabularyMeaning`（释义，含 `BookId`）← `VocabularyBook`（教材，含 `Grade`/`EducationLevel`/`Category`）

### 已有脚本

- `script/build-script/07-vocabulary.build.sh` — 构建镜像（`$REPO_ROOT` 上下文 + `src/Host/Dockerfile`）
- `src/services/ruoyu.vocabulary/start.sh` — 运行容器（`ruoyu-net`，端口 5008，DB `ruoyu_study_vocabulary`）

### 缺失

- 无 `frontend/` 目录
- 无 `wwwroot/` 静态文件托管
- Dockerfile 只有后端构建（两阶段），缺前端构建阶段
- Program.cs 无 `UseStaticFiles` / `MapFallbackToFile`

## 设计决策

| 决策点 | 结论 | 原因 |
|--------|------|------|
| 前端位置 | `src/services/ruoyu.vocabulary/frontend/` | 参照 doclibrary，服务自包含 |
| 前端技术栈 | Vue 3 + TS + Element Plus + Vite + axios | 与 doclibrary/admin_portal 一致 |
| 路由 | vue-router hash 模式 | 2 页面标准做法，比 doclibrary 手动 hash 更清晰 |
| Shell | 轻量顶部导航 | 初期仅 2 页面，后续可扩展为侧边栏 |
| 构建输出 | Vite 输出到 `../wwwroot`，Dockerfile 复制进 Host | doclibrary 标准模式 |
| API 前缀拆分 | 外部系统 `/api`，管理后台 `/admin` | 按调用者隔离，用户明确确认 |
| 前端 UT | 不做 | doclibrary 前端也无 UT，初期以手动联调为主 |

## 前端结构

```
src/services/ruoyu.vocabulary/frontend/
  package.json              # name: vocabulary-admin, vue3 + element-plus + vite + axios
  index.html
  vite.config.ts            # outDir → ../wwwroot；dev proxy /admin → localhost:5008
  tsconfig.json
  tsconfig.app.json
  tsconfig.node.json
  src/
    main.ts                 # createApp + ElementPlus + 主题样式
    App.vue                 # 轻量 shell：顶部导航 + <router-view>
    router/index.ts         # vue-router hash 模式，2 条路由
    views/
      BooksView.vue         # 教材管理（CRUD 表格 + 表单对话框）
      ImportView.vue        # 单词导入（教材下拉 + 释义表单）
    services/
      api.ts                # axios 实例 + 响应拦截器（解包信封）
      bookApi.ts            # 教材 API 函数
      vocabularyApi.ts      # 单词 API 函数
    types/index.ts          # Book, Vocabulary, Meaning 前端类型
    styles/                 # element 主题 token + 全局样式
```

## 页面设计

### 1. 教材管理（BooksView.vue）

**布局**：顶部操作栏（"新增教材"按钮 + 搜索框）+ 教材表格 + 分页。

**表格列**：教材名称、分类、学段、年级、排序、状态（开关）、操作（编辑/删除）。

**新增/编辑表单**（对话框）：
- 教材名称（必填）
- 分类（下拉，使用 BookCategories 的中文枚举：小学英语/初中英语/.../儿童英语）
- 学段（下拉：小学/初中/高中/大学/研究生/...）
- 年级（文本输入，如"初一"/"高一"/"一年级"）
- 出版社（文本输入）
- 描述（文本域）
- 排序号（数字）
- 状态（启用/禁用开关）
- 图标 URL（文本输入）

**删除**：点击删除 → ConfirmDialog 二次确认 → 调用删除接口。

### 2. 单词导入（ImportView.vue）

**布局**：居中卡片式表单。

**表单字段**：
- 教材（必选，下拉，调用 `GET /admin/vocabulary-books` 获取列表）
- 单词（必填，文本输入）
- 音标（可选，文本输入，如 `/ˈæp.əl/`）
- 词性（下拉：n./v./adj./adv./prep./conj./pron./int./art.）
- 释义（必填，文本输入，如"苹果"）
- 例句（可选，文本域）

**提交**：校验必填 → 调用 `POST /admin/vocabulary` → 成功提示"导入成功"并清空表单；失败显示后端返回的错误消息。

**说明**：同一单词可重复导入（选择不同教材或不同词性），后端 `AddOrUpdateAsync` 会按 word 查找已有记录并新增 meaning。

## API 路由前缀拆分

### 保持 `/api`（外部业务系统调用）—— 4 个

| 端点 | 用途 |
|---|---|
| `GET /api/vocabulary/{wordId}?bookId=` | 查单词详情（学生端展示） |
| `GET /api/vocabulary?keyword=&page=&size=` | 搜索单词 |
| `POST /api/vocabulary/question` | 获取题目（题库/作业系统调） |
| `GET /api/vocabulary-books/all` | 列出全部教材（学生选书） |

### 移到 `/admin`（仅管理后台）—— 12 个

| 端点 | 用途 |
|---|---|
| `POST /api/vocabulary` → `POST /admin/vocabulary` | 新增/更新单词（导入） |
| 全部 12 个 `/api/vocabulary-books/*` → `/admin/vocabulary-books/*` | 教材 CRUD、分类/年级筛选、教材内单词 |

### 实现方式

在 `VocabularyHttpEndpoints.cs` 中分两个 group：

```csharp
var apiGroup = app.MapGroup("/api");       // 外部业务系统
var adminGroup = app.MapGroup("/admin");    // 管理后台

// 外部
apiGroup.MapGet("/vocabulary/{wordId}", GetVocabulary);
apiGroup.MapGet("/vocabulary", SearchVocabulary);
apiGroup.MapPost("/vocabulary/question", GetQuestion);
apiGroup.MapGet("/vocabulary-books/all", GetAllBooks);

// 管理后台
adminGroup.MapPost("/vocabulary", AddOrUpdateVocabulary);
adminGroup.MapPost("/vocabulary-books", AddBook);
adminGroup.MapPut("/vocabulary-books", UpdateBook);
// ... 其余 vocabulary-books 端点
```

**影响**：
- Domain Service 层**不动**，仅路由映射变化
- 现有 Domain.Tests（39 个）**不受影响**（测 Service 层）
- 现有 Service.Tests（9 个，仅测 Convertor）**不受影响**
- 前端 dev proxy 代理 `/admin` → `localhost:5008`

## Dockerfile 多阶段构建

参照 `src/services/ruoyu.doclibrary/src/Host/Dockerfile`，改为三阶段：

```dockerfile
# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /frontend
COPY src/services/ruoyu.vocabulary/frontend/package*json ./
RUN npm ci --registry=${NPM_REGISTRY}
COPY src/services/ruoyu.vocabulary/frontend/ ./
RUN npm run build

# ========== Stage 2: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src
COPY src/services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj src/services/ruoyu.vocabulary/src/Database/
COPY src/services/ruoyu.vocabulary/src/Domain/Ruoyu.Study.Vocabulary.Domain.csproj src/services/ruoyu.vocabulary/src/Domain/
COPY src/services/ruoyu.vocabulary/src/Service/Ruoyu.Study.Vocabulary.Service.csproj src/services/ruoyu.vocabulary/src/Service/
COPY src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj src/services/ruoyu.vocabulary/src/Host/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj src/ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
RUN dotnet restore "src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj"
COPY src/services/ruoyu.vocabulary/src/ src/services/ruoyu.vocabulary/src/
COPY src/ruoyu.common/ src/ruoyu.common/
COPY --from=frontend-build /wwwroot ./src/services/ruoyu.vocabulary/src/Host/wwwroot
RUN dotnet publish "src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .
EXPOSE 5008
ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]
```

**关键**：`COPY --from=frontend-build /wwwroot ./src/services/ruoyu.vocabulary/src/Host/wwwroot` 将前端构建产物注入后端发布。

## Program.cs 改动

在 `app.MapVocabularyHttpEndpoints()` 之前加静态文件中间件：

```csharp
app.UseDefaultFiles();
app.UseStaticFiles();
```

在 `app.MapVocabularyHttpEndpoints()` 之后加 SPA fallback：

```csharp
app.MapFallbackToFile("index.html");
```

**效果**：
- `GET /` → 前端 index.html
- `GET /admin/*`（前端路由）→ 未命中 API 时 fallback 到 index.html
- `/api/*` 和 `/admin/*`（API）→ 照常走后端端点

## 前端 API 层设计

### services/api.ts

```ts
import axios from 'axios';

const api = axios.create({ timeout: 30000 });

api.interceptors.response.use(
  (resp) => {
    const body = resp.data;
    if (body && body.success === false) {
      return Promise.reject(new Error(body.message || 'Request failed'));
    }
    return body?.data ?? body;
  },
  (err) => {
    const msg = err.response?.data?.message || err.message || 'Network error';
    return Promise.reject(new Error(msg));
  }
);

export default api;
```

### services/bookApi.ts

```ts
import api from './api';
import type { Book, BookListResponse } from '@/types';

export const getBooks = () => api.get<BookListResponse>('/admin/vocabulary-books');
export const addBook = (data: Partial<Book>) => api.post<{ id: string }>('/admin/vocabulary-books', data);
export const updateBook = (data: Book) => api.put('/admin/vocabulary-books', data);
export const deleteBook = (id: string) => api.delete(`/admin/vocabulary-books/${id}`);
```

### services/vocabularyApi.ts

```ts
import api from './api';

export const addVocabulary = (payload: {
  word: { word: string; phonetic?: string };
  meaning: { bookId: string; partOfSpeech?: string; meaning: string; example?: string };
}) => api.post('/admin/vocabulary', payload);
```

## 数据流

### 教材管理

1. 管理员打开 `GET /` → 前端首页 → 点击"教材管理"
2. `BooksView` 挂载 → 调用 `GET /admin/vocabulary-books` → 后端返回教材列表 → 渲染表格
3. 点击"新增教材" → 对话框 → 填写表单 → 调用 `POST /admin/vocabulary-books` → 刷新列表
4. 点击"编辑" → 回填表单 → 调用 `PUT /admin/vocabulary-books` → 刷新列表
5. 点击"删除" → 二次确认 → 调用 `DELETE /admin/vocabulary-books/{id}` → 刷新列表

### 单词导入

1. 管理员打开 `GET /` → 前端首页 → 点击"单词导入"
2. `ImportView` 挂载 → 调用 `GET /admin/vocabulary-books` 填充教材下拉
3. 选择教材 → 填写单词/音标/词性/释义/例句 → 点击"导入"
4. 前端校验必填 → 调用 `POST /admin/vocabulary`（body 含 word + meaning）
5. 后端 `AddOrUpdateAsync`：按 word 查找已有记录，不存在则新建 Vocabulary；新增 Meaning 关联到该 Vocabulary 和 BookId
6. 成功 → 前端提示"导入成功"并清空表单；失败 → 显示后端错误消息

## 错误处理

后端 `VocabularyHttpResponse` 信封格式**不变**：
- 成功：`{ "success": true, "data": ... }`
- 失败：`{ "success": false, "message": "..." }`

前端统一在 axios 拦截器解包，组件只 catch Error 显示 `ElMessage`。

HTTP 状态码保持现状：400（参数校验）、404（未找到）、500（内部错误）。

## 构建与运行

### 构建脚本

`script/build-script/07-vocabulary.build.sh` **无需结构性改动**（已用 `$REPO_ROOT` 上下文 + `src/Host/Dockerfile`，多阶段构建自动跑前端阶段）。

仅需更新 `IMAGE_TAG` 为当天日期（`20260724`）。

### 运行脚本

`src/services/ruoyu.vocabulary/start.sh` **无需改动**（已在 `ruoyu-net`，端口 5008，DB `ruoyu_study_vocabulary`）。

### 本地开发

1. 基础设施：`script/env-script/01-postgres/start.sh` + `script/env-script/06-consul/start.sh`（与所有服务共享）
2. 后端：`dotnet run --project src/Host`（端口 5008，Consul 提供连接串，回退用 `ConnectionStrings:Default`）
3. 前端：`cd frontend && npm install && npm run dev`（端口 5175，Vite proxy `/admin` → `localhost:5008`）

### 生产构建

```bash
bash script/build-script/07-vocabulary.build.sh   # 构建镜像
bash src/services/ruoyu.vocabulary/start.sh       # 运行容器
```

访问 `http://localhost:5008` → 前端首页。

## 改动清单

### 新增文件

| 文件 | 用途 |
|---|---|
| `frontend/package.json` | 前端依赖 |
| `frontend/index.html` | 入口 HTML |
| `frontend/vite.config.ts` | Vite 配置（输出 wwwroot + dev proxy） |
| `frontend/tsconfig*.json` | TS 配置 |
| `frontend/src/main.ts` | Vue 应用入口 |
| `frontend/src/App.vue` | 轻量 shell（顶部导航 + router-view） |
| `frontend/src/router/index.ts` | vue-router 配置 |
| `frontend/src/views/BooksView.vue` | 教材管理页 |
| `frontend/src/views/ImportView.vue` | 单词导入页 |
| `frontend/src/services/api.ts` | axios 实例 + 拦截器 |
| `frontend/src/services/bookApi.ts` | 教材 API |
| `frontend/src/services/vocabularyApi.ts` | 单词 API |
| `frontend/src/types/index.ts` | 前端类型定义 |
| `frontend/src/styles/*` | 主题样式 |

### 修改文件

| 文件 | 改动 |
|---|---|
| `src/Host/Dockerfile` | 增加 frontend-build 三阶段构建 |
| `src/Host/Program.cs` | 加 `UseDefaultFiles`/`UseStaticFiles`/`MapFallbackToFile` |
| `src/Service/VocabularyHttpEndpoints.cs` | 拆分为 `/api` + `/admin` 两个 group |
| `script/build-script/07-vocabulary.build.sh` | 仅更新 IMAGE_TAG |

### 不变

- Domain 层（Model、DomainService、Repository 接口）
- Database 层（Entity、DbContext、Repository 实现）
- DTO / Convertor
- 全部 48 个测试
- `start.sh`

## 测试计划

### 后端

- 现有 48 个测试**不改动**（Domain.Tests 测 Service 层、Service.Tests 测 Convertor，均不受路由前缀影响）
- 路由前缀拆分后，手动验证 `/api/vocabulary/{wordId}` 和 `/admin/vocabulary` 均可正常响应

### 前端

- 初期不做单元测试（与 doclibrary 一致）
- 手动联调验证：
  1. 教材管理：增/改/删/查
  2. 单词导入：选教材 → 填单词 → 提交 → 成功提示
  3. 单词导入：重复导入同一单词到不同教材 → 后端新增 meaning 而非新建 Vocabulary
  4. 错误场景：必填为空 → 400 提示；后端异常 → 500 提示

### 构建验证

1. `cd frontend && npm install && npm run build` → 产物输出到 `src/Host/wwwroot`
2. `bash script/build-script/07-vocabulary.build.sh` → 镜像构建成功
3. `bash src/services/ruoyu.vocabulary/start.sh` → 容器启动，访问 `http://localhost:5008` 看到前端首页

## 风险与注意事项

1. **SPA fallback 与 API 路由冲突**：`MapFallbackToFile("index.html")` 必须放在所有 API 映射之后，确保 `/api/*` 和 `/admin/*`（API）优先匹配后端端点，仅未命中时才 fallback 到前端。
2. **前端路由使用 hash 模式**：避免与后端路由前缀（`/api`、`/admin`）产生歧义。
3. **wwwroot 目录**：Vite 构建产物输出到 `src/Host/wwwroot`，需确保 `.gitignore` 忽略构建产物（但 Dockerfile 构建时由 frontend-build 阶段生成，不依赖本地文件）。
4. **现有调用方**：本次仅改动管理后台端点路由（`/api/vocabulary-books/*` → `/admin/vocabulary-books/*`），若有外部系统已调用这些端点需同步更新。经核查，vocabulary-books 端点目前仅计划由管理前端调用，无外部依赖。

## 参考文档

- `src/services/ruoyu.doclibrary/src/Host/Dockerfile` — 三阶段构建模板
- `src/services/ruoyu.doclibrary/frontend/vite.config.ts` — Vite 配置模板
- `src/services/ruoyu.doclibrary/src/Host/Program.cs` — 静态文件托管模板
- `src/services/ruoyu.vocabulary/docs/development/ErrorHandling.md` — 错误处理规范
- `src/services/ruoyu.vocabulary/docs/development/Testing.md` — 测试规范
- `src/services/ruoyu.vocabulary/docs/development/Deployment.md` — 部署规范
