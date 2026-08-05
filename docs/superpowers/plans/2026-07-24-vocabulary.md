# Vocabulary Frontend + Self-Contained Deployment Implementation Plan

> Historical plan: the service moved to [Lexarbor](https://github.com/philfanzhou/Lexarbor) on 2026-08-05. Paths and commands below describe the pre-extraction repository and are not current Ruoyu.Study instructions.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a self-contained Vue3 admin frontend to the vocabulary service (book management + single-word import), served by the ASP.NET Host from `wwwroot`, built as a single Docker image — and split API route prefixes by caller (`/api` for external systems, `/admin` for the management console).

**Architecture:** Vue3 SPA built by Vite into the backend's `wwwroot/`, ASP.NET Host serves it via `UseStaticFiles` + `MapFallbackToFile`. Dockerfile gains a frontend-build stage (node:20-alpine) before the existing backend-build stage. API endpoints split into two route groups (`/api` vs `/admin`) based on caller.

**Tech Stack:** Vue 3.5 + TypeScript + Element Plus + Vite 8 + axios + vue-router (hash mode) · .NET 8 + ASP.NET Core Minimal APIs · Docker multi-stage build

## Global Constraints

- 文档先行：行为变化必须先改正式文档，再改代码（但本计划基于已提交的设计文档，实施即执行已批准的设计）
- 代码为准：不得编造行为或完成状态
- 前端技术栈沿用项目现有选择：Vue 3 + TS + Element Plus + Vite + axios，不引入新 UI 库
- 后端编码：文件作用域命名空间、异步方法 `Async` 后缀、注释/日志/异常消息用英文
- .NET 8、`<Nullable>enable</Nullable>`、`<LangVersion>latest</LangVersion>`
- 只使用稳定版 NuGet 包，禁止浮动版本
- 构建脚本上下文始终为 `$REPO_ROOT`（仓库根目录）
- 服务端口固定 5008（Program.cs 硬编码）
- 数据库名 `ruoyu_study_vocabulary`，网络 `ruoyu-net`

---

## File Structure

### Create (frontend — `src/services/ruoyu.vocabulary/frontend/`)

| File | Responsibility |
|---|---|
| `package.json` | Frontend dependencies (vue, element-plus, vite, axios, vue-router) |
| `index.html` | SPA entry HTML |
| `vite.config.ts` | Vite config: build output → `../wwwroot`, dev proxy `/admin` → `localhost:5008` |
| `tsconfig.json` / `tsconfig.app.json` / `tsconfig.node.json` | TypeScript config |
| `src/main.ts` | Vue app bootstrap (createApp + ElementPlus + styles) |
| `src/App.vue` | Lightweight shell: top nav + `<router-view>` |
| `src/router/index.ts` | vue-router hash mode, 2 routes |
| `src/types/index.ts` | Frontend type definitions (Book, Vocabulary, Meaning, API responses) |
| `src/services/api.ts` | axios instance + response interceptor (unwrap envelope) |
| `src/services/bookApi.ts` | Book API functions |
| `src/services/vocabularyApi.ts` | Vocabulary API functions |
| `src/views/BooksView.vue` | Book management page (CRUD table + form dialog) |
| `src/views/ImportView.vue` | Word import page (book selector + meaning form) |
| `src/styles/app.scss` | Global styles + Element Plus theme tokens |

### Modify (backend)

| File | Change |
|---|---|
| `src/Host/Dockerfile` | Add frontend-build stage (3-stage total) |
| `src/Host/Program.cs` | Add `UseDefaultFiles()` + `UseStaticFiles()` + `MapFallbackToFile("index.html")` |
| `src/Service/VocabularyHttpEndpoints.cs` | Split into `/api` group (4 endpoints) + `/admin` group (12 endpoints) |
| `script/build-script/07-vocabulary.build.sh` | Update `IMAGE_TAG` to `20260724` |

### Unchanged

- Domain layer (Models, DomainServices, Repository interfaces)
- Database layer (Entities, DbContext, Repository implementations)
- DTOs / Convertor
- All 48 existing tests
- `start.sh`

---

## Task 1: Frontend Project Scaffolding

**Files:**
- Create: `src/services/ruoyu.vocabulary/frontend/package.json`
- Create: `src/services/ruoyu.vocabulary/frontend/index.html`
- Create: `src/services/ruoyu.vocabulary/frontend/vite.config.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/tsconfig.json`
- Create: `src/services/ruoyu.vocabulary/frontend/tsconfig.app.json`
- Create: `src/services/ruoyu.vocabulary/frontend/tsconfig.node.json`
- Create: `src/services/ruoyu.vocabulary/frontend/src/env.d.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/.gitignore`

**Interfaces:**
- Produces: `frontend/package.json` with build script, Task 2 depends on `npm install` working
- Produces: `frontend/vite.config.ts` with `outDir: '../wwwroot'`, Task 10 build verification depends on this

- [ ] **Step 1: Create package.json**

Create `src/services/ruoyu.vocabulary/frontend/package.json`:
```json
{
  "name": "vocabulary-admin",
  "version": "1.0.0",
  "type": "module",
  "scripts": {
    "dev": "vite",
    "build": "vue-tsc -b && vite build",
    "preview": "vite preview"
  },
  "dependencies": {
    "@element-plus/icons-vue": "^2.3.1",
    "axios": "^1.15.2",
    "element-plus": "^2.10.0",
    "vue": "^3.5.32",
    "vue-router": "^4.6.4"
  },
  "devDependencies": {
    "@types/node": "^25.6.0",
    "@vitejs/plugin-vue": "^6.0.6",
    "@vue/tsconfig": "^0.9.1",
    "sass": "^1.80.0",
    "typescript": "~6.0.2",
    "unplugin-auto-import": "^0.18.3",
    "unplugin-vue-components": "^0.27.4",
    "vite": "^8.0.10",
    "vue-tsc": "^3.2.7"
  }
}
```

- [ ] **Step 2: Create index.html**

Create `src/services/ruoyu.vocabulary/frontend/index.html`:
```html
<!DOCTYPE html>
<html lang="zh-CN">
  <head>
    <meta charset="UTF-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>词汇管理</title>
  </head>
  <body>
    <div id="app"></div>
    <script type="module" src="/src/main.ts"></script>
  </body>
</html>
```

- [ ] **Step 3: Create vite.config.ts**

Create `src/services/ruoyu.vocabulary/frontend/vite.config.ts`:
```ts
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import AutoImport from 'unplugin-auto-import/vite'
import Components from 'unplugin-vue-components/vite'
import { ElementPlusResolver } from 'unplugin-vue-components/resolvers'
import { fileURLToPath, URL } from 'node:url'

export default defineConfig({
  plugins: [
    vue(),
    AutoImport({ resolvers: [ElementPlusResolver({ importStyle: false })] }),
    Components({ resolvers: [ElementPlusResolver({ importStyle: false })] })
  ],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    host: '0.0.0.0',
    port: 5175,
    proxy: {
      '/admin': {
        target: 'http://localhost:5008',
        changeOrigin: true
      }
    }
  },
  build: {
    outDir: '../wwwroot',
    chunkSizeWarningLimit: 600,
    rolldownOptions: {
      onLog(_level, log) {
        if (log.code === 'INVALID_ANNOTATION') return
      }
    }
  }
})
```

- [ ] **Step 4: Create tsconfig.json**

Create `src/services/ruoyu.vocabulary/frontend/tsconfig.json`:
```json
{
  "files": [],
  "references": [
    { "path": "./tsconfig.app.json" },
    { "path": "./tsconfig.node.json" }
  ]
}
```

- [ ] **Step 5: Create tsconfig.app.json**

Create `src/services/ruoyu.vocabulary/frontend/tsconfig.app.json`:
```json
{
  "extends": "@vue/tsconfig/tsconfig.dom.json",
  "include": ["src/**/*", "src/**/*.vue"],
  "exclude": ["src/**/__tests__/*"],
  "compilerOptions": {
    "tsBuildInfoFile": "./node_modules/.tmp/tsconfig.app.tsbuildinfo",
    "paths": {
      "@/*": ["./src/*"]
    },
    "types": ["node"]
  }
}
```

- [ ] **Step 6: Create tsconfig.node.json**

Create `src/services/ruoyu.vocabulary/frontend/tsconfig.node.json`:
```json
{
  "include": ["vite.config.ts"],
  "compilerOptions": {
    "tsBuildInfoFile": "./node_modules/.tmp/tsconfig.node.tsbuildinfo",
    "target": "ES2022",
    "lib": ["ES2023"],
    "module": "ESNext",
    "types": ["node"],
    "skipLibCheck": true,
    "moduleResolution": "bundler",
    "allowImportingTsExtensions": true,
    "isolatedModules": true,
    "moduleDetection": "force",
    "noEmit": true,
    "strict": true,
    "noUnusedLocals": true,
    "noUnusedParameters": true,
    "noFallthroughCasesInSwitch": true,
    "noUncheckedSideEffectImports": true
  }
}
```

- [ ] **Step 7: Create env.d.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/env.d.ts`:
```ts
/// <reference types="vite/client" />

declare module '*.vue' {
  import type { DefineComponent } from 'vue'
  const component: DefineComponent<{}, {}, any>
  export default component
}
```

- [ ] **Step 8: Create .gitignore**

Create `src/services/ruoyu.vocabulary/frontend/.gitignore`:
```
node_modules
dist
*.local
.DS_Store
```

- [ ] **Step 9: Install dependencies**

Run:
```bash
cd src/services/ruoyu.vocabulary/frontend && npm install
```
Expected: `npm install` completes successfully, `node_modules` created.

- [ ] **Step 10: Commit**

```bash
cd src/services/ruoyu.vocabulary/frontend && git add . && git commit -m "feat(vocabulary): scaffold Vue3 + Element Plus frontend"
```

---

## Task 2: Frontend Types & API Layer

**Files:**
- Create: `src/services/ruoyu.vocabulary/frontend/src/types/index.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/api.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/bookApi.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/services/vocabularyApi.ts`

**Interfaces:**
- Produces: `Book`, `VocabularyMeaning`, `BookListResponse`, `BoolResponse` types — Task 3 & 4 views consume these
- Produces: `bookApi` (getBooks, addBook, updateBook, deleteBook) — Task 3 BooksView consumes
- Produces: `vocabularyApi` (addVocabulary) — Task 4 ImportView consumes

- [ ] **Step 1: Create types/index.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/types/index.ts`:
```ts
export interface Book {
  id: string
  bookName: string
  description?: string
  publisher?: string
  educationLevel?: string
  grade?: string
  category?: string
  displayOrder: number
  status: boolean
  iconUrl?: string
}

export interface VocabularyMeaning {
  vocabularyId?: string
  bookId: string
  partOfSpeech?: string
  meaning: string
  example?: string
}

export interface BookListResponse {
  success: boolean
  data: { books: Book[] }
}

export interface BoolResponse {
  success: boolean
  data: { success: boolean }
}
```

- [ ] **Step 2: Create services/api.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/services/api.ts`:
```ts
import axios from 'axios'

const api = axios.create({ timeout: 30000 })

api.interceptors.response.use(
  (resp) => {
    const body = resp.data
    if (body && body.success === false) {
      return Promise.reject(new Error(body.message || 'Request failed'))
    }
    return body?.data ?? body
  },
  (err) => {
    const msg = err.response?.data?.message || err.message || 'Network error'
    return Promise.reject(new Error(msg))
  }
)

export default api
```

- [ ] **Step 3: Create services/bookApi.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/services/bookApi.ts`:
```ts
import api from './api'
import type { Book } from '@/types'

export interface BookListData {
  books: Book[]
}

export const getBooks = () => api.get<BookListData>('/admin/vocabulary-books')

export const addBook = (data: Partial<Book>) =>
  api.post<{ id: string }>('/admin/vocabulary-books', data)

export const updateBook = (data: Book) =>
  api.put('/admin/vocabulary-books', data)

export const deleteBook = (id: string) =>
  api.delete(`/admin/vocabulary-books/${id}`)
```

- [ ] **Step 4: Create services/vocabularyApi.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/services/vocabularyApi.ts`:
```ts
import api from './api'
import type { VocabularyMeaning } from '@/types'

export interface AddVocabularyPayload {
  word: { word: string; phonetic?: string }
  meaning: VocabularyMeaning
}

export const addVocabulary = (payload: AddVocabularyPayload) =>
  api.post('/admin/vocabulary', payload)
```

- [ ] **Step 5: Commit**

```bash
git add src/services/ruoyu.vocabulary/frontend/src/types src/services/ruoyu.vocabulary/frontend/src/services
git commit -m "feat(vocabulary): add frontend types and API layer"
```

---

## Task 3: Books Management View

**Files:**
- Create: `src/services/ruoyu.vocabulary/frontend/src/views/BooksView.vue`

**Interfaces:**
- Consumes: `bookApi` (getBooks, addBook, updateBook, deleteBook) from Task 2
- Consumes: `Book` type from Task 2
- Produces: BooksView page — Task 5 router registers it

- [ ] **Step 1: Create BooksView.vue**

Create `src/services/ruoyu.vocabulary/frontend/src/views/BooksView.vue`:
```vue
<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import type { FormInstance, FormRules } from 'element-plus'
import { getBooks, addBook, updateBook, deleteBook } from '@/services/bookApi'
import type { Book } from '@/types'

const books = ref<Book[]>([])
const loading = ref(false)
const dialogVisible = ref(false)
const editingId = ref<string | null>(null)
const formRef = ref<FormInstance>()

const form = ref<Partial<Book>>({
  bookName: '',
  description: '',
  publisher: '',
  educationLevel: '',
  grade: '',
  category: '',
  displayOrder: 0,
  status: true,
  iconUrl: ''
})

const rules: FormRules = {
  bookName: [{ required: true, message: '请输入教材名称', trigger: 'blur' }]
}

async function loadBooks() {
  loading.value = true
  try {
    const data = await getBooks()
    books.value = data.books
  } catch (e: any) {
    ElMessage.error(e.message)
  } finally {
    loading.value = false
  }
}

function openCreate() {
  editingId.value = null
  form.value = {
    bookName: '', description: '', publisher: '',
    educationLevel: '', grade: '', category: '',
    displayOrder: 0, status: true, iconUrl: ''
  }
  dialogVisible.value = true
}

function openEdit(book: Book) {
  editingId.value = book.id
  form.value = { ...book }
  dialogVisible.value = true
}

async function handleSubmit() {
  await formRef.value?.validate()
  try {
    if (editingId.value) {
      await updateBook(form.value as Book)
      ElMessage.success('更新成功')
    } else {
      await addBook(form.value)
      ElMessage.success('新增成功')
    }
    dialogVisible.value = false
    loadBooks()
  } catch (e: any) {
    ElMessage.error(e.message)
  }
}

async function handleDelete(book: Book) {
  await ElMessageBox.confirm(`确认删除教材「${book.bookName}」？`, '确认删除', { type: 'warning' })
  try {
    await deleteBook(book.id)
    ElMessage.success('删除成功')
    loadBooks()
  } catch (e: any) {
    ElMessage.error(e.message)
  }
}

onMounted(loadBooks)
</script>

<template>
  <div class="books-view">
    <div class="toolbar">
      <el-button type="primary" @click="openCreate">新增教材</el-button>
    </div>

    <el-table v-loading="loading" :data="books" stripe border>
      <el-table-column prop="bookName" label="教材名称" />
      <el-table-column prop="category" label="分类" width="100" />
      <el-table-column prop="educationLevel" label="学段" width="80" />
      <el-table-column prop="grade" label="年级" width="80" />
      <el-table-column prop="displayOrder" label="排序" width="60" />
      <el-table-column label="状态" width="80">
        <template #default="{ row }">
          <el-tag :type="row.status ? 'success' : 'info'">
            {{ row.status ? '启用' : '禁用' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="操作" width="160" fixed="right">
        <template #default="{ row }">
          <el-button link type="primary" @click="openEdit(row)">编辑</el-button>
          <el-button link type="danger" @click="handleDelete(row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>

    <el-dialog v-model="dialogVisible" :title="editingId ? '编辑教材' : '新增教材'" width="500px">
      <el-form ref="formRef" :model="form" :rules="rules" label-width="80px">
        <el-form-item label="名称" prop="bookName">
          <el-input v-model="form.bookName" placeholder="如：初中英语词汇" />
        </el-form-item>
        <el-form-item label="分类" prop="category">
          <el-input v-model="form.category" placeholder="如：初中英语" />
        </el-form-item>
        <el-form-item label="学段" prop="educationLevel">
          <el-input v-model="form.educationLevel" placeholder="如：初中" />
        </el-form-item>
        <el-form-item label="年级" prop="grade">
          <el-input v-model="form.grade" placeholder="如：初一" />
        </el-form-item>
        <el-form-item label="出版社" prop="publisher">
          <el-input v-model="form.publisher" />
        </el-form-item>
        <el-form-item label="排序" prop="displayOrder">
          <el-input-number v-model="form.displayOrder" :min="0" />
        </el-form-item>
        <el-form-item label="状态" prop="status">
          <el-switch v-model="form.status" />
        </el-form-item>
        <el-form-item label="描述" prop="description">
          <el-input v-model="form.description" type="textarea" :rows="3" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" @click="handleSubmit">确定</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.books-view { padding: 16px; }
.toolbar { margin-bottom: 16px; }
</style>
```

- [ ] **Step 2: Commit**

```bash
git add src/services/ruoyu.vocabulary/frontend/src/views/BooksView.vue
git commit -m "feat(vocabulary): add book management view"
```

---

## Task 4: Word Import View

**Files:**
- Create: `src/services/ruoyu.vocabulary/frontend/src/views/ImportView.vue`

**Interfaces:**
- Consumes: `getBooks` from `@/services/bookApi` (Task 2) for book dropdown
- Consumes: `addVocabulary` from `@/services/vocabularyApi` (Task 2)
- Produces: ImportView page — Task 5 router registers it

- [ ] **Step 1: Create ImportView.vue**

Create `src/services/ruoyu.vocabulary/frontend/src/views/ImportView.vue`:
```vue
<script setup lang="ts">
import { ref, onMounted } from 'vue'
import { ElMessage } from 'element-plus'
import type { FormInstance, FormRules } from 'element-plus'
import { getBooks } from '@/services/bookApi'
import { addVocabulary } from '@/services/vocabularyApi'
import type { Book } from '@/types'

const formRef = ref<FormInstance>()
const books = ref<Book[]>([])
const loading = ref(false)

const form = ref({
  bookId: '',
  word: '',
  phonetic: '',
  partOfSpeech: '',
  meaning: '',
  example: ''
})

const rules: FormRules = {
  bookId: [{ required: true, message: '请选择教材', trigger: 'change' }],
  word: [{ required: true, message: '请输入单词', trigger: 'blur' }],
  meaning: [{ required: true, message: '请输入释义', trigger: 'blur' }]
}

const partOfSpeechOptions = [
  'n.', 'v.', 'adj.', 'adv.', 'prep.', 'conj.', 'pron.', 'int.', 'art.'
]

async function loadBooks() {
  try {
    const data = await getBooks()
    books.value = data.books
  } catch (e: any) {
    ElMessage.error(e.message)
  }
}

function resetForm() {
  form.value = { bookId: '', word: '', phonetic: '', partOfSpeech: '', meaning: '', example: '' }
}

async function handleSubmit() {
  await formRef.value?.validate()
  loading.value = true
  try {
    await addVocabulary({
      word: { word: form.value.word, phonetic: form.value.phonetic || undefined },
      meaning: {
        bookId: form.value.bookId,
        partOfSpeech: form.value.partOfSpeech || undefined,
        meaning: form.value.meaning,
        example: form.value.example || undefined
      }
    })
    ElMessage.success('导入成功')
    resetForm()
  } catch (e: any) {
    ElMessage.error(e.message)
  } finally {
    loading.value = false
  }
}

onMounted(loadBooks)
</script>

<template>
  <div class="import-view">
    <el-card shadow="never">
      <template #header>
        <span class="card-title">单词导入</span>
      </template>
      <el-form
        ref="formRef"
        :model="form"
        :rules="rules"
        label-width="80px"
        v-loading="loading"
        style="max-width: 480px"
      >
        <el-form-item label="教材" prop="bookId">
          <el-select v-model="form.bookId" placeholder="请选择教材" style="width: 100%">
            <el-option
              v-for="book in books"
              :key="book.id"
              :label="book.bookName"
              :value="book.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="单词" prop="word">
          <el-input v-model="form.word" placeholder="如：apple" />
        </el-form-item>
        <el-form-item label="音标" prop="phonetic">
          <el-input v-model="form.phonetic" placeholder="如：/ˈæp.əl/" />
        </el-form-item>
        <el-form-item label="词性" prop="partOfSpeech">
          <el-select v-model="form.partOfSpeech" placeholder="请选择词性" clearable style="width: 100%">
            <el-option v-for="pos in partOfSpeechOptions" :key="pos" :label="pos" :value="pos" />
          </el-select>
        </el-form-item>
        <el-form-item label="释义" prop="meaning">
          <el-input v-model="form.meaning" placeholder="如：苹果" />
        </el-form-item>
        <el-form-item label="例句" prop="example">
          <el-input v-model="form.example" type="textarea" :rows="3" placeholder="如：I eat an apple." />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="handleSubmit">导入</el-button>
          <el-button @click="resetForm">清空</el-button>
        </el-form-item>
      </el-form>
    </el-card>
  </div>
</template>

<style scoped>
.import-view { padding: 16px; }
.card-title { font-weight: 600; font-size: 16px; }
</style>
```

- [ ] **Step 2: Commit**

```bash
git add src/services/ruoyu.vocabulary/frontend/src/views/ImportView.vue
git commit -m "feat(vocabulary): add word import view"
```

---

## Task 5: App Shell, Router & Entry Point

**Files:**
- Create: `src/services/ruoyu.vocabulary/frontend/src/router/index.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/App.vue`
- Create: `src/services/ruoyu.vocabulary/frontend/src/main.ts`
- Create: `src/services/ruoyu.vocabulary/frontend/src/styles/app.scss`

**Interfaces:**
- Consumes: `BooksView` from Task 3, `ImportView` from Task 4
- Produces: runnable SPA — Task 10 build verification depends on this

- [ ] **Step 1: Create router/index.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/router/index.ts`:
```ts
import { createRouter, createWebHashHistory } from 'vue-router'
import type { RouteRecordRaw } from 'vue-router'
import BooksView from '@/views/BooksView.vue'
import ImportView from '@/views/ImportView.vue'

const routes: RouteRecordRaw[] = [
  { path: '/', redirect: '/books' },
  { path: '/books', name: 'books', component: BooksView },
  { path: '/import', name: 'import', component: ImportView }
]

const router = createRouter({
  history: createWebHashHistory(),
  routes
})

export default router
```

- [ ] **Step 2: Create App.vue**

Create `src/services/ruoyu.vocabulary/frontend/src/App.vue`:
```vue
<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
</script>

<template>
  <div class="vocabulary-admin">
    <header class="app-header">
      <div class="brand">词汇管理</div>
      <nav class="nav">
        <RouterLink to="/books">教材管理</RouterLink>
        <RouterLink to="/import">单词导入</RouterLink>
      </nav>
    </header>
    <main class="app-main">
      <RouterView />
    </main>
  </div>
</template>

<style scoped>
.vocabulary-admin {
  min-height: 100vh;
  background: #f5f7fa;
}
.app-header {
  display: flex;
  align-items: center;
  gap: 32px;
  height: 56px;
  padding: 0 24px;
  background: #fff;
  border-bottom: 1px solid #ebeef5;
}
.brand {
  font-size: 18px;
  font-weight: 600;
  color: #303133;
}
.nav {
  display: flex;
  gap: 24px;
}
.nav a {
  color: #606266;
  text-decoration: none;
  font-size: 14px;
}
.nav a.router-link-active {
  color: #409eff;
  font-weight: 600;
}
.app-main {
  max-width: 1200px;
  margin: 0 auto;
}
</style>
```

- [ ] **Step 3: Create main.ts**

Create `src/services/ruoyu.vocabulary/frontend/src/main.ts`:
```ts
import { createApp } from 'vue'
import App from './App.vue'
import router from './router'
import ElementPlus from 'element-plus'
import 'element-plus/dist/index.css'
import './styles/app.scss'

const app = createApp(App)
app.use(router)
app.use(ElementPlus)
app.mount('#app')
```

- [ ] **Step 4: Create styles/app.scss**

Create `src/services/ruoyu.vocabulary/frontend/src/styles/app.scss`:
```scss
* {
  box-sizing: border-box;
}

body {
  margin: 0;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto,
    'Helvetica Neue', Arial, 'PingFang SC', 'Hiragino Sans GB',
    'Microsoft YaHei', sans-serif;
  -webkit-font-smoothing: antialiased;
  -moz-osx-font-smoothing: grayscale;
}
```

- [ ] **Step 5: Verify dev build works**

Run:
```bash
cd src/services/ruoyu.vocabulary/frontend && npm run build
```
Expected: build completes, output in `src/Host/wwwroot/` (index.html + assets/).

- [ ] **Step 6: Commit**

```bash
git add src/services/ruoyu.vocabulary/frontend/src/router src/services/ruoyu.vocabulary/frontend/src/App.vue src/services/ruoyu.vocabulary/frontend/src/main.ts src/services/ruoyu.vocabulary/frontend/src/styles
git commit -m "feat(vocabulary): add app shell, router and entry point"
```

---

## Task 6: Dockerfile — Multi-Stage Frontend Build

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Host/Dockerfile`

**Interfaces:**
- Produces: 3-stage Dockerfile — Task 10 build verification depends on this

- [ ] **Step 1: Rewrite Dockerfile**

Replace the entire contents of `src/services/ruoyu.vocabulary/src/Host/Dockerfile` with:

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
ARG BUILD_CONFIGURATION=Release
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

RUN dotnet publish "src/services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 3: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .
EXPOSE 5008
ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]
```

- [ ] **Step 2: Commit**

```bash
git add src/services/ruoyu.vocabulary/src/Host/Dockerfile
git commit -m "feat(vocabulary): add frontend-build stage to Dockerfile"
```

---

## Task 7: Program.cs — Static Files & SPA Fallback

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Host/Program.cs`

**Interfaces:**
- Produces: static file serving + SPA fallback — Task 10 runtime verification depends on this

- [ ] **Step 1: Add static files middleware**

In `src/services/ruoyu.vocabulary/src/Host/Program.cs`, find the line:
```csharp
// Configure the HTTP request pipeline.
app.MapVocabularyHttpEndpoints();
```

Insert before it:
```csharp
// Configure the HTTP request pipeline.
app.UseDefaultFiles();
app.UseStaticFiles();
```

- [ ] **Step 2: Add SPA fallback**

In `src/services/ruoyu.vocabulary/src/Host/Program.cs`, find the line:
```csharp
app.MapGet("/", () => "Vocabulary WebAPI host is running.");
```

Replace it with:
```csharp
app.MapFallbackToFile("index.html");
```

- [ ] **Step 3: Commit**

```bash
git add src/services/ruoyu.vocabulary/src/Host/Program.cs
git commit -m "feat(vocabulary): add static files serving and SPA fallback"
```

---

## Task 8: API Route Prefix Split

**Files:**
- Modify: `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs`

**Interfaces:**
- Consumes: all existing endpoint handler methods (unchanged bodies)
- Produces: `/api` group (4 endpoints) + `/admin` group (12 endpoints)

- [ ] **Step 1: Replace the route group mapping**

In `src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs`, find:
```csharp
public static IEndpointRouteBuilder MapVocabularyHttpEndpoints(this IEndpointRouteBuilder app)
{
    var group = app.MapGroup("/api");

    // ===== Vocabulary endpoints (4) =====
    group.MapGet("/vocabulary/{wordId}", GetVocabulary);
    group.MapGet("/vocabulary", SearchVocabulary);
    group.MapPost("/vocabulary", AddOrUpdateVocabulary);
    group.MapPost("/vocabulary/question", GetQuestion);

    // ===== VocabularyBook endpoints (12) =====
    group.MapPost("/vocabulary-books", AddBook);
    group.MapPut("/vocabulary-books", UpdateBook);
    ...
```

Replace the group mapping section (from `var group = app.MapGroup("/api");` through the last `group.MapDelete(...)`) with:

```csharp
public static IEndpointRouteBuilder MapVocabularyHttpEndpoints(this IEndpointRouteBuilder app)
{
    // /api — external business systems (student, question bank, homework)
    var apiGroup = app.MapGroup("/api");
    apiGroup.MapGet("/vocabulary/{wordId}", GetVocabulary);
    apiGroup.MapGet("/vocabulary", SearchVocabulary);
    apiGroup.MapPost("/vocabulary/question", GetQuestion);
    apiGroup.MapGet("/vocabulary-books/all", GetAllBooks);

    // /admin — management frontend only
    var adminGroup = app.MapGroup("/admin");
    adminGroup.MapPost("/vocabulary", AddOrUpdateVocabulary);
    adminGroup.MapPost("/vocabulary-books", AddBook);
    adminGroup.MapPut("/vocabulary-books", UpdateBook);
    adminGroup.MapGet("/vocabulary-books/{id}", GetBook);
    adminGroup.MapGet("/vocabulary-books", SearchBooks);
    adminGroup.MapGet("/vocabulary-books/by-category", GetBooksByCategory);
    adminGroup.MapGet("/vocabulary-books/categories", GetAllCategories);
    adminGroup.MapGet("/vocabulary-books/education-levels", GetAllEducationLevels);
    adminGroup.MapGet("/vocabulary-books/grades", GetAllGrades);
    adminGroup.MapGet("/vocabulary-books/grades-by-level", GetGradesByEducationLevel);
    adminGroup.MapGet("/vocabulary-books/{id}/words", GetBookWords);
    adminGroup.MapDelete("/vocabulary-books/{id}", DeleteBook);

    return app;
}
```

- [ ] **Step 2: Add required using directive**

The file already has `using Microsoft.AspNetCore.Route;` — verify `using Microsoft.AspNetCore.Builder;` and `using Microsoft.AspNetCore.Routing;` are present (they are, per the existing `MapGroup` usage). No new usings needed.

- [ ] **Step 3: Build to verify**

Run:
```bash
cd src/services/ruoyu.vocabulary/src && dotnet build Ruoyu.Study.Vocabulary.sln --configuration Release
```
Expected: build succeeds with 0 errors.

- [ ] **Step 4: Run existing tests**

Run:
```bash
cd src/services/ruoyu.vocabulary/src && dotnet test Ruoyu.Study.Vocabulary.sln --configuration Release --no-build
```
Expected: all 48 tests pass (Domain.Tests test Service layer, Service.Tests test Convertor — neither depends on route prefixes).

- [ ] **Step 5: Commit**

```bash
git add src/services/ruoyu.vocabulary/src/Service/VocabularyHttpEndpoints.cs
git commit -m "feat(vocabulary): split API routes into /api (external) and /admin (management)"
```

---

## Task 9: Update Build Script IMAGE_TAG

**Files:**
- Modify: `script/build-script/07-vocabulary.build.sh`

**Interfaces:**
- Produces: updated build script — Task 10 production build uses this

- [ ] **Step 1: Update IMAGE_TAG**

In `script/build-script/07-vocabulary.build.sh`, change:
```bash
IMAGE_TAG="20260501"
```
to:
```bash
IMAGE_TAG="20260724"
```

- [ ] **Step 2: Commit**

```bash
git add script/build-script/07-vocabulary.build.sh
git commit -m "chore(vocabulary): bump IMAGE_TAG to 20260724"
```

---

## Task 10: Build Verification

**Files:** none (verification only)

**Interfaces:**
- Consumes: everything (Task 1-9)

- [ ] **Step 1: Verify frontend build**

Run:
```bash
cd src/services/ruoyu.vocabulary/frontend && npm run build
```
Expected: build succeeds, output in `src/Host/wwwroot/` (index.html + assets/).

- [ ] **Step 2: Verify backend build**

Run:
```bash
cd src/services/ruoyu.vocabulary/src && dotnet build Ruoyu.Study.Vocabulary.sln --configuration Release
```
Expected: 0 errors.

- [ ] **Step 3: Verify all tests pass**

Run:
```bash
cd src/services/ruoyu.vocabulary/src && dotnet test Ruoyu.Study.Vocabulary.sln --configuration Release --no-build
```
Expected: 48 tests pass.

- [ ] **Step 4: Verify Docker image builds**

Run:
```bash
bash script/build-script/07-vocabulary.build.sh
```
Expected: image `ruoyu.study.vocabulary:20260724` builds successfully.

- [ ] **Step 5: Run container and verify frontend serves**

Run:
```bash
bash src/services/ruoyu.vocabulary/start.sh
```
Then in another shell:
```bash
curl -s http://localhost:5008/ | head -20
```
Expected: returns HTML containing `<div id="app">` (the SPA index.html).

Verify API still works:
```bash
curl -s "http://localhost:5008/api/vocabulary?keyword=test&page=1&size=10"
```
Expected: returns `{ "success": true, "data": ... }` envelope.

Verify admin route works:
```bash
curl -s http://localhost:5008/admin/vocabulary-books
```
Expected: returns book list (or empty list if no books).

Stop the container:
```bash
docker stop ruoyu-vocabulary && docker rm ruoyu-vocabulary
```

---

## Self-Review

**Spec coverage:**
- Frontend (Vue3 + Element Plus + Vite + axios + vue-router) → Tasks 1-5 ✅
- Book management page → Task 3 ✅
- Word import page → Task 4 ✅
- Dockerfile 3-stage build → Task 6 ✅
- Program.cs static files + SPA fallback → Task 7 ✅
- API prefix split (/api + /admin) → Task 8 ✅
- axios interceptor envelope unwrap → Task 2 ✅
- Build script IMAGE_TAG → Task 9 ✅
- Build verification → Task 10 ✅

**Placeholder scan:** No TBD/TODO/"implement later" found. All code blocks complete.

**Type consistency:**
- `Book` type used in Task 2 (definition), Task 3 (BooksView), Task 4 (ImportView) — consistent ✅
- `bookApi.getBooks` returns `BookListData` (Task 2) consumed by Task 3 and Task 4 ✅
- `addVocabulary` payload shape (Task 2) matches `ImportView` usage (Task 4) ✅
- Route names `/admin/vocabulary`, `/admin/vocabulary-books` match endpoint registration (Task 8) and API functions (Task 2) ✅

