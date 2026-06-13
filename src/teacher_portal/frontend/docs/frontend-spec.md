# Teacher Portal 前端 Spec

## 技术栈

| 项目 | 技术 |
|------|------|
| 框架 | Vue 3 + TypeScript |
| UI 库 | 无（纯手写 CSS） |
| HTTP 客户端 | 原生 fetch API |
| 构建工具 | Vite |
| 入口 | `src/main.ts` |

---

## 项目结构

```
src/teacher_portal/frontend/src/
├── App.vue                          # 主应用，欢迎页 + 抽屉面板
├── main.ts                          # 入口
├── components/
│   ├── BrandHeader.vue              # 品牌头部（Logo + 标题）
│   ├── LoginDialog.vue              # 登录弹窗（手机号+验证码 / SSO）
│   ├── StudentSelector.vue          # 学生选择器
│   ├── BaseDrawer.vue               # 通用抽屉容器
│   ├── CloseButton.vue              # 关闭按钮
│   ├── ImageViewer.vue              # 图片查看器
│   ├── BatchReviewList.vue          # 批量审核错题列表（含单条编辑）
│   └── RecordList.vue               # 错题本列表
└── types/
    └── index.ts                     # 类型定义
```

---

## 页面布局

### 整体结构

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader（Logo + 标题）                               │
│  学生名称栏（可切换学生）                                   │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  ┌────────────────────────────────────────────────────┐  │
│  │  已登录状态:                                        │  │
│  │  ┌──────────────────────────────────────────────┐  │  │
│  │  │  欢迎区域：头像 + "你好，XX老师"              │  │  │
│  │  │  副标题：教师工作台 · 管理学生学习进度         │  │  │
│  │  └──────────────────────────────────────────────┘  │  │
│  │  ┌──────────────────────────────────────────────┐  │  │
│  │  │  操作卡片:                                     │  │  │
│  │  │  ┌──────────────┐  ┌──────────────┐          │  │  │
│  │  │  │ 错题审核      │  │ 查看错题本    │          │  │  │
│  │  │  │ 审核学生提交   │  │ 浏览学生错题  │          │  │  │
│  │  │  └──────────────┘  └──────────────┘          │  │  │
│  │  └──────────────────────────────────────────────┘  │  │
│  │  退出登录按钮                                       │  │
│  └────────────────────────────────────────────────────┘  │
│                                                          │
│  ┌────────────────────────────────────────────────────┐  │
│  │  未登录状态:                                        │  │
│  │  教师登录提示卡片 → 点击弹出 LoginDialog             │  │
│  └────────────────────────────────────────────────────┘  │
│                                                          │
│  BaseDrawer: 错题审核                                    │
│  └── BatchReviewList（批量审核错题列表）                 │
│      ├── 每条错题可：勾选、编辑学科/年级、点击缩略图看原图  │
│      └── 底部操作：批量确认 / 批量驳回                     │
│                                                          │
│  BaseDrawer: 错题本                                      │
│  └── RecordList（学生错题记录列表）                       │
│                                                          │
│  LoginDialog / StudentSelector / ImageViewer             │
└──────────────────────────────────────────────────────────┘
```

---

## 功能模块详细说明

### 1. 认证与登录

| 功能 | 说明 |
|------|------|
| 短信登录 | 手机号 + 验证码，调用 `/api/auth/sms-login` |
| SSO 登录 | 从 User Portal 跳转，POST refreshToken 到 `/api/auth/sso` |
| Session 恢复 | 页面加载时从 localStorage 恢复 token 和用户数据 |
| Token 过期检测 | 解码 JWT 检查 exp |
| 教师身份验证 | 登录后验证 `isTeacher` 字段 |

**SSO 流程**：
1. User Portal 点击"我是老师"
2. POST 表单提交 `refreshToken` 到 `/api/auth/sso`
3. Teacher Portal 后端验证 refreshToken，签发新 JWT
4. 前端存储 token 并恢复会话

### 2. 欢迎页与操作入口

| 功能 | 说明 |
|------|------|
| 问候语 | 根据时段显示"早上好/下午好/晚上好" |
| 错题审核入口 | 点击打开审核抽屉 |
| 查看错题本入口 | 仅选中学生后显示，点击打开错题本抽屉 |
| 学生切换 | 顶部学生名称栏，点击弹出 StudentSelector |
| 退出登录 | 清除所有本地状态 |

### 3. 错题批量审核（核心流程）

| 功能 | 说明 |
|------|------|
| 待审核列表 | 展示待审核的错题条目（含科目、年级、缩略图） |
| 单条选择 | 每条错题左侧有复选框，可单独勾选 |
| 单条编辑 | 每条错题可单独编辑学科和年级 |
| 图片查看 | **点击缩略图直接弹出原图查看器**，无需进入单独详情界面 |
| 批量审核 | 选中多条错题后一键批量确认或批量驳回 |
| 科目筛选 | 按教师负责的科目筛选待审核错题 |

**不再保留单条错题单独审批界面，所有操作在批量列表中完成。**

**单条错题卡片布局**：
```
┌─────────────────────────────────────────────────────────┐
│ ☑️  [缩略图]  学科: [▼语文▼]  年级: [▼5年级▼]          │
│        (点击看原图)                                      │
│  错误类型: 题目理解错误                                    │
│  学生: XX同学  创建时间: 2026-05-31 14:30                 │
└─────────────────────────────────────────────────────────┘
```

**批量审核流程**：
1. `BatchReviewList` 加载待审核错题条目列表
2. 教师对每条错题可进行：
   - 勾选（标记为要批量处理）
   - 修改学科（下拉选择）
   - 修改年级（下拉选择）
   - 点击缩略图 → 直接弹出 `ImageViewer` 查看原图
3. 教师勾选多条错题
4. 点击底部"批量确认"或"批量驳回"按钮
   - 批量确认：将勾选错题状态设为已确认（reviewStatus=2）
   - 批量驳回：弹出备注输入框，将勾选错题状态设为已驳回（reviewStatus=3）
5. 调用 `POST /api/mistake/batch-review` 批量处理，**携带每条的最新学科和年级信息**
6. 刷新列表

**审核通过后端处理流程（重要）**：

当错题审核通过后，后端自动执行以下操作：

1. **OSS 图片路径迁移**
   - 将图片从 `uploads/` 目录迁移到 `mistakes/` 目录
   - 路径格式：`uploads/xxx` → `mistakes/xxx`
   - 更新数据库中错题的图片路径
   - 调用 `CompleteUploadReview` gRPC 接口完成迁移

2. **删除上传记录**
   - 调用学生服务删除对应的上传记录
   - 条件：当前上传记录关联的**所有**错题都已审核完毕
   - 调用 `DeleteUploadRecordAfterReview` gRPC 接口

**批量审核时每个上传记录单独处理原则**：

⚠️ **重要约束**：批量审核时，即使一次提交多个错题，**每个上传记录（SourceUploadId）也必须单独处理**。

具体要求：
1. **收集阶段**：遍历所有待审核的错题，收集每个错题关联的 SourceUploadId
2. **逐个检查**：对每个 SourceUploadId，单独调用 `GetMistakeItemsByUpload` 检查是否还有待审核的错题
3. **条件判断**：仅当该 SourceUploadId 下**所有**错题都已审核通过（非 PendingReview 状态）时，才执行 OSS 迁移和上传记录删除
4. **独立处理**：不同 SourceUploadId 之间互不影响，一个失败不影响另一个

**流程示意**：
```
批量审核请求 → 遍历每个错题 → 收集 SourceUploadId → 对每个 SourceUploadId：
  ├── 调用 GetMistakeItemsByUpload 查询该上传记录下的所有错题
  ├── 检查是否还有 PendingReview 状态的错题
  ├── 若无 PendingReview（全部已审核）→ 调用 CompleteUploadReview → 调用 DeleteUploadRecordAfterReview
  └── 若仍有 PendingReview → 跳过，等待下次审核
```

**审核驳回后端处理流程**：

当错题被驳回时：
1. 删除该错题条目
2. 标记对应的上传记录为"已退回"
3. 如果所有关联错题都已删除，标记上传记录为"已退回"

**批量审核特殊处理**：
- 每个上传记录独立判断是否需要删除
- 如果一次批量审核涉及多个上传记录，每个上传记录单独执行上述流程

**批量审核 API Payload**：
```typescript
interface BatchReviewItem {
  id: string;
  subject: number;  // 最新学科
  grade: number;    // 最新年级
}

interface BatchReviewRequest {
  items: BatchReviewItem[];
  reviewStatus: 2 | 3;  // 2=已确认，3=已驳回
  reviewComment?: string;
}
```

### 4. 错题本

| 功能 | 说明 |
|------|------|
| 错题列表 | 展示选中学生的所有错题记录 |
| 筛选 | 按学科、审核状态筛选 |
| 查看详情 | 查看错题图片和完整信息 |
| 编辑 | 修改错题属性 |

### 5. 学生选择器

| 功能 | 说明 |
|------|------|
| 多学生切换 | 教师可关联多个学生（家长角色） |
| 默认学生 | 自动选择 `isDefault=true` 的学生 |
| 影响范围 | 切换学生后刷新错题本列表 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| `/api/auth/sms-login` | POST | 短信验证码登录 |
| `/api/auth/send-sms-code` | POST | 发送验证码 |
| `/api/auth/sso` | POST | SSO 登录（接收 refreshToken） |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/auth/check-teacher` | GET | 检查教师身份 |
| `/api/mistake/pending-items` | GET | 获取待审核错题条目列表（含科目/年级/缩略图） |
| `/api/mistake/batch-review` | POST | 批量审核（确认/驳回多条错题，支持更新学科和年级） |
| `/api/mistake/list` | GET | 获取学生错题列表 |
| `/api/mistake/:id` | GET | 获取单个错题详情 |
| `/api/mistake/:id/return` | POST | 退回错题 |
| `/api/image/?path=...` | GET | 获取图片 |

---

## 核心类型定义

```typescript
interface Student {
  id: string; name: string; grade?: string; gradeName?: string;
  school?: string; isDefault: boolean;
}

interface TeacherUserInfo {
  id?: string; userId?: string; phone: string; username?: string;
  subjects?: number[]; subjectsName?: string[]; [key: string]: unknown;
}

interface LoginResponse {
  success: boolean; message?: string; accessToken: string;
  refreshToken?: string; userInfo: TeacherUserInfo; isTeacher: boolean;
  students: Student[]; hasStudent: boolean;
}

interface PendingReviewItem {
  id: string; studentId: string; subject: number; subjectName: string;
  grade: number; gradeName: string; sourceUploadId: string;
  thumbnailUrl: string | null; imageUrl: string | null;
  imageCount: number; type: number; errorTypeName: string;
  createdAt: string;
}

// 批量审核时的单条编辑项
interface EditableReviewItem extends PendingReviewItem {
  isSelected: boolean;       // 是否已勾选
  editSubject: number;       // 编辑中的学科
  editGrade: number;         // 编辑中的年级
}

interface SourceRegion {
  sourceImagePath: string;
  boundingBox?: { x1: number; y1: number; x2: number; y2: number; };
}

interface RecordItem {
  id: string; recordType?: string; type?: string; status: string;
  taskType?: string; thumbnailUrl?: string; imageUrl?: string;
  imageCount: number; subject?: string | number; subjectName?: string;
  grade?: string | number; gradeName?: string; comments?: string;
  description?: string; knowledgePoint?: string; failReason?: string;
  pdfUrl?: string; title?: string; imageUrls?: string[];
  thumbnailUrls?: string[]; errorType?: string | number;
  errorTypeName?: string; createdAt: string; [key: string]: unknown;
}
```

---

## 组件交互关系

```
App.vue
├── BrandHeader
├── StudentSelector（全局）
├── LoginDialog（全局）
│
├── [已登录] 欢迎页
│   ├── 错题审核卡片 → BaseDrawer(BatchReviewList)
│   │   ├── BatchReviewList
│   │   │   ├── ImageViewer（点击缩略图弹出）
│   │   │   └── 底部：批量确认 / 批量驳回
│   │   └── CloseButton
│   │
│   ├── 查看错题本卡片 → BaseDrawer(MistakeList)
│   │   ├── RecordList
│   │   └── CloseButton
│   │
│   └── 退出登录
│
└── [未登录] 登录提示 → LoginDialog
```

---

## 设计规范

- **UI 风格**：移动端优先，纯手写 CSS，与 User Portal 视觉统一
- **抽屉**：`BaseDrawer` 通用组件，最大宽度 800px，从右侧滑入
- **审核交互**：**单界面完成所有操作**，无列表→详情两级导航
- **图片查看**：点击缩略图直接弹出 `ImageViewer`，无额外详情页
- **单条编辑**：每条错题内嵌学科和年级下拉选择器，实时编辑
- **批量处理**：勾选多条后批量提交，API 携带每条的最新信息
- **登录方式**：支持短信验证码和 SSO 两种方式
- **认证**：JWT Token 存 localStorage，fetch 请求自动附加 Authorization Header
- **教师身份**：登录响应中 `isTeacher` 字段控制功能可见性
