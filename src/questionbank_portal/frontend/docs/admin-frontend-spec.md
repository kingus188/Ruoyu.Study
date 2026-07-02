# Admin Frontend Spec

本文档定义题库管理前端（位于 `src/questionbank_portal/frontend/`，与 `src/user_portal/frontend/`、`src/teacher_portal/frontend/` 同级；**部署时与 `ruoyu.questionBank` backend 在同一个 Docker 镜像中运行**）的技术栈、目录结构、路由、与后端 API 的集成方式。

## 1. 概述

管理前端是 Vue 3 单页应用，与后端服务在**同一个 docker 容器**中运行（端口 5007 同时提供 API 和 SPA）。**未集成鉴权**（沿用 `admin_portal` 的内网环境假设）。

**目录位置**：`src/questionbank_portal/frontend/`（与其他门户 `user_portal`、`teacher_portal` 同级；后端 `ruoyu.questionBank` 服务在 `src/services/` 下，部署时通过多阶段 Dockerfile 单镜像集成）。

## 2. 技术栈

| 项目 | 技术 |
|------|------|
| 框架 | Vue 3 + Composition API (`<script setup>`) |
| 语言 | TypeScript |
| 构建工具 | Vite |
| UI 库 | Element Plus + @element-plus/icons-vue |
| 路由 | vue-router（history 模式） |
| HTTP 客户端 | Axios（每个 service 文件一个 `axios.create({timeout})` 实例） |
| 状态管理 | 无（沿用 `admin_portal` 模式，状态局部 `ref()`） |

## 3. 目录结构

```
src/questionbank_portal/frontend/        # 与 user_portal/teacher_portal 同级
├── package.json
├── package-lock.json
├── vite.config.ts                       # 端口 8091，proxy /admin → :5007
├── tsconfig.json / .app.json / .node.json
├── index.html                           # 含 <title>__APP_TITLE__</title>
├── public/favicon.svg
├── .gitignore
├── docs/admin-frontend-spec.md          # 本文件
└── src/
    ├── main.ts                           # createApp + ElementPlus + router
    ├── App.vue                           # 布局（侧边栏 + 主区域）
    ├── style.css                         # 全局样式
    ├── env.d.ts                          # import.meta.env 类型
    ├── router/index.ts                   # 4 个路由
    ├── views/
    │   ├── KnowledgeView.vue             # 知识点管理（树形 + 增删改）
    │   ├── TagView.vue                   # 标签管理（列表 + 增删改）
    │   └── QuestionView.vue              # 题目管理（列表 + 搜索 + 查看 + 删除）
    ├── services/
    │   ├── knowledgeApi.ts
    │   ├── tagApi.ts
    │   └── questionApi.ts
    ├── types/
    │   └── index.ts                      # 响应 DTO 类型
    └── components/
        └── ApiErrorHandler.ts            # getXxxErrorMessage 工具函数
```

## 4. 路由

| 路径 | 视图 | meta.title |
|------|------|-----------|
| `/` | redirect to `/questions` | — |
| `/questions` | QuestionView | `题目管理` |
| `/knowledges` | KnowledgeView | `知识点管理` |
| `/tags` | TagView | `标签管理` |

`router.beforeEach` 设置 `document.title = ${to.meta.title} - ${__APP_TITLE__}`，与 `admin_portal` 同模式。

## 5. 与后端 API 的集成

### 5.1 API 路径约定

**前端代码使用相对路径 `/admin/...`（不加 `/api` 前缀）**，dev 走 vite proxy，prod 走 nginx 反代到 backend 同源。

### 5.2 Vite 代理（dev）

```ts
// vite.config.ts
server: {
  port: 8091,
  proxy: {
    '/admin': { target: 'http://localhost:5007', changeOrigin: true },
  },
}
```

### 5.3 Nginx 反代（prod，单 docker）

`nginx.conf`（与后端同容器，nginx 监听 5007，反代 `/admin/` 到本机 :5007）：

```nginx
server {
  listen 5007;
  location /admin/ { proxy_pass http://127.0.0.1:5007/admin/; ... }
  location / { try_files $uri $uri/ /index.html; }
}
```

> 注意：单 docker 模式下，nginx 与 ASP.NET Core 同进程会有端口冲突。**生产环境实际方案**是直接由 ASP.NET Core 提供静态文件（不走 nginx），参考 `Program.cs` 中的 `MapWhen` 块和 `Host/Dockerfile` 第 1 阶段。`nginx.conf` 仅作为独立部署模式下的备选方案。

### 5.4 后端集成方式（生产环境实际方案）

参考 `Identity` 服务的成熟模式：

1. `Program.cs` 中 `MapWhen(LocalPort == httpPort, !/admin, !/health, !/swagger)` 块：
   - `UseDefaultFiles()` → 自动找 `index.html`
   - 自定义中间件拦截 `/index.html`，把 `__APP_TITLE__` 替换为 `APP_TITLE` 配置值，并注入 `window.__APP_TITLE__`
   - `UseStaticFiles()` → 提供 `wwwroot` 下的资源
   - 内层 `MapWhen(_ => true, ...)` + `Request.Path = "/index.html"` → SPA fallback（Vue Router history 模式）
2. 静态文件服务**不全局启用**，避免污染 API 路径
3. `Dockerfile` 第 1 阶段构建 `src/questionbank_portal/frontend/`，第 2 阶段把 `dist/` 复制到 `Host/wwwroot/`

## 6. 页面功能（v1 范围）

### 6.1 KnowledgeView（知识点管理）

- 树形展示（按 `parent_id` 层级）
- 新增/编辑：弹窗表单（name、parentId、subject、grade、description、userId）
- 删除：仅当 `is_referenced == false`（后端 422 拒绝）
- 列表分页

### 6.2 TagView（标签管理）

- 列表（按 `name` 升序 或 `usageCount` 降序）
- 模糊搜索
- 新增/编辑：弹窗表单（name、color、description、userId）
- 颜色：HEX 格式（前端用 `<el-color-picker>` 或 `<input type="color">`）
- 删除：仅当 `usageCount == 0`（后端 422 拒绝）
- 显示 `usageCount` 列

### 6.3 QuestionView（题目管理）

- 列表（搜索：subject、grade、level、type、keyword、tagId）
- 详情：显示图片（OSS presigned URL）、Knowledge/Tag 关联
- 删除（弹窗确认）
- **不做**新增/编辑（用户明确 v1 不做上传功能）

## 7. 错误处理

所有 service 文件暴露 `getXxxErrorMessage(error)` 工具函数（与 `admin_portal` 同模式），从 `error.response?.data?.message` 提取后端的 `{success:false, message, errorCode}` 响应中的 message 字段。视图层用 `ElMessage.error(...)` 显示。

## 8. 构建与运行

### 8.1 Dev 模式

```bash
cd src/questionbank_portal/frontend
npm install
npm run dev   # 启动 Vite dev server :8091，自动代理 /admin 到 :5007
```

### 8.2 生产构建

```bash
cd src/questionbank_portal/frontend
npm install
npm run build  # 输出 dist/，由 Dockerfile 复制到 Host/wwwroot/
```

### 8.3 Docker 单镜像构建

```bash
./script/build-script/06-questionbank.build.sh
# 镜像：ruoyu.study.questionbank:<tag>
# 包含 backend (ASP.NET Core) + src/questionbank_portal/frontend (静态文件)
```

### 8.4 Docker 启动

```bash
cd .. && ./start.sh
# 容器名：ruoyu-questionbank
# 暴露：5007 → 5007
# 环境变量：APP_TITLE=ruoyu-questionbank（自动注入页面 title）
```

## 9. 环境变量

| 变量 | 默认 | 说明 |
|------|------|------|
| `APP_TITLE` | `Ruoyu.Study.QuestionBank.Admin` | 浏览器 tab 标题 |

应用启动时由 ASP.NET Core 读取 `builder.Configuration["APP_TITLE"]`：
- 替换 `index.html` 中 `__APP_TITLE__` 字符串
- 把 `<script>window.__APP_TITLE__ = '...'</script>` 注入 `<head>` 供前端 JS 读取

`start.sh` 默认传 `-e APP_TITLE="${CONTAINER_NAME}"`。
