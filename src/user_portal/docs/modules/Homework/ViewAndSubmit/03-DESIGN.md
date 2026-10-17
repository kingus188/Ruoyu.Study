# Homework (User Portal) — 设计说明 (DESIGN)

## 设计决策

### 作业本 tab 是否复用 RecordList + RecordCard

**决策：不复用 RecordCard，新建 `HomeworkList.vue` 作为作业本 tab 主体。**

理由：
1. RecordCard 是为"上传记录"设计的（图片格 + 描述 + 时间戳），作业需要的是"任务卡片"（标题 + 学科 + 状态 + 截止日期 + 分组 header）。
2. 作业有 3 种状态分组 + 2 种类型（Normal / PeriodicCheckIn），RecordCard 不支持这种层次结构。
3. PeriodicCheckIn 需要日历视图，RecordCard / RecordDetail 的抽屉模式容纳不下。

**RecordList 改动**：保留 tab 框架，但 `homework` 分类的渲染切换为 `<HomeworkList>`。

### 组件层次

```
RecordList.vue (tab 框架，保留)
  ├── pending tab → <RecordCard>（不变）
  ├── mistake tab → <RecordCard>（不变）
  └── homework tab → <HomeworkList>（新建）
        ├── 分组 header：Pending（N）/ Submitted（N）/ Reviewed（N）
        ├── 分组内：<HomeworkCard>（新建）
        │     └── 点击 → <HomeworkDetail>（新建，BaseDrawer 抽屉）
        │           ├── Normal → 展示 + 提交按钮 → <SubmitModal>
        │           └── PeriodicCheckIn → 日历 + 每日签到 → <DailySubmitModal>
        └── 分页 footer（复用现有 pagination）
```

### 学生身份解析

- 学生 ID 从 `useAuth` / JWT claim `sub` 解析，前端不手动构造。
- `apiFetch('/api/homework?status=1&page=1')` 不带 `student_id` → 后端从 JWT 解析 `student_id`。

### 图片上传链路

复用学生站点的现有上传流程：
1. 前端：`multipart/form-data` 上传到 `/api/student/upload`，BFF 调用 Student
   `StageImage`，由 Student 后端写入 SeaweedFS。
2. 返回 `image_paths: string[]`。
3. 提交时随 `POST .../submit` body 一起传。

### 日历视图布局

- 顶部展示窗口期（`windowStart` ~ `windowEnd`）+ 要求天数（`periodDays`）。
- 日期网格：7 列（周一~周日），每格显示日期数字 + 状态色点 + 缩略图（如有）。
- 颜色语义：absent=灰 / submitted=绿 / late=橙 / reviewed=蓝。
- 点击格子 → 展开当日详情（图片 + 打分 + 评语）；未提交的日期显示"签到"按钮。
- 当天（`DateTime.Today`）高亮边框。

### 提交状态机

```
Pending → [submit] → Submitted → [teacher review] → Reviewed
                                      ↓
                              （学生不能再次提交，除非教师退回）
```

前端校验：
- Reviewed 状态的作业 → "提交"按钮隐藏。
- Pending / Submitted 状态 → 显示"提交"按钮。

### 状态映射

| 状态值 | 含义 | 标签 | 颜色 |
|--------|------|------|------|
| 1 | Pending | 待提交 | orange |
| 2 | Submitted | 已提交 | blue |
| 3 | Reviewed | 已批阅 | green |

## 关键接口签名

见 [02-SPEC.md §接口规格](./02-SPEC.md)。

## 目录与文件结构

```
src/user_portal/frontend/src/
├── components/
│   ├── RecordList.vue                    # 改：homework tab → render HomeworkList
│   ├── HomeworkList.vue                  # 新建：作业本主体（分组 + 分页）
│   ├── HomeworkCard.vue                  # 新建：单条作业卡片
│   ├── HomeworkDetail.vue                # 新建：作业详情 drawer（含提交入口 + 日历）
│   ├── SubmitModal.vue                   # 新建：正常作业提交 modal（OSS 上传）
│   ├── DailySubmitModal.vue              # 新建：每日打卡 modal
│   ├── RecordCard.vue                    # 改：删除 homework 类型分支
│   ├── RecordDetail.vue                  # 改：删除 homework-detail section
│   └── CalendarGrid.vue                  # 新建：打卡日历网格（HomeworkDetail 内嵌）
├── types/
│   └── index.ts                          # 改：删除 RecordItem.homeworkInfo
└── styles/
    └── global.css                        # 改：删除 homework 相关 CSS 类
```

## 数据流

### 加载作业列表

```
学生进入作业本 tab
  → HomeworkList.setup
  → apiFetch('/api/homework?status=0&page=1&size=20')
  → 按 status 分组 → render 3 个分组
  → 切换筛选 apiFetch('...&status=1' / '...&status=2' / '...&status=3')
```

### 提交普通作业

```
学生点击作业 card
  → HomeworkDetail 打开 drawer
  → 学生点击"提交作业"
  → SubmitModal 打开
  → 选择图片（OSS 上传）→ 填写备注
  → 点击"提交"
  → apiFetch(`/api/homework/${id}/submit POST { studentId, partIds, comments }`)（见 NormalHomeworkSubmission.md）
  → 成功 → toast "提交成功" → 刷新 detail + 列表
  → 失败 → toast errorCode 中文
```

### 每日打卡签到

```
学生点击今天的日历格（今天未打卡）或 "今日签到"
  → DailySubmitModal 打开
  → 上传 1–9 张图片
  → 点击"签到"
  → apiFetch(`/api/student/homework/${id}/daily-submit POST { studentId, subDate, partIds, timezoneOffsetMinutes }`)（见 DailyCheckInSubmission.md）
  → 成功 → toast "签到成功" → 刷新日历
  → 失败 → toast errorCode 中文
```

### 回看已打卡照片

```
CalendarGrid 加载完日历 → emit('loaded', view) → HomeworkDetail 持有 calendarView
  → todayEntry = submissions.find(date === 今天)
      ├── todayEntry.status === 'submitted' → 主按钮 "查看今日打卡"
      ├── todayEntry === null（今天不在周期内）→ 主按钮禁用 "不在打卡周期内"
      └── 其余 → 主按钮 "今日签到"

点击日历格（CalendarGrid 只对 status==='submitted' 或今天放行）
  → status === 'submitted' → ImagePreview（imagePaths → size=full，缩略图 size=medium）
  → 否则（今天未打卡）→ DailySubmitModal
```

> 日历只由 CalendarGrid 请求一次，通过 `loaded` 事件回传给 HomeworkDetail 判断按钮状态，避免父子各请求一遍。

## 错误处理

| 场景 | 处理 |
|------|------|
| API 400 + errorCode | toast errorCode 对应中文 |
| API 404 | 提示"作业不存在或已被删除"，关闭 drawer |
| API 403 | 提示"无权操作此作业" |
| API 500 | 提示"服务器异常，请稍后重试" |
| 图片上传失败 | toast "图片上传失败，请重试" |
| 网络断开 | toast "网络异常，请检查网络连接" |

## 复用资产

| 资产 | 用途 |
|------|------|
| `BaseDrawer`（@shared）| HomeworkDetail / SubmitModal / DailySubmitModal 的容器 |
| `CloseButton`（@shared）| drawer 关闭按钮 |
| `EmptyState`（@shared）| 作业列表空态 |
| `SkeletonCard`（@shared）| 列表加载骨架屏 |
| `pagination`（RecordList 现有）| 作业列表分页 |
| `useAuth（apiFetch + userInfo）`| HTTP 调用 + 学生身份 |
| `useToast` | 全局 toast 反馈 |
| upload pipeline（RecordList 现有图片上传）| OSS presigned URL → SeaweedFS |

## 样式规范

- 跟随学生站点 Stone 色系（`--color-text-primary: #1c1917; --brand-color: #78716c; --brand-surface: #fafaf9;` 等）。
- 颜色编码来自现有 `--color-accent-orange/blue/green-bg` 语义变量。
- 卡片、按钮、标签复用现有 `.card` / `.btn-*` / `.tag` CSS 变量。
- 新增 CSS 在 `global.css` 或 scoped `<style>` 内定义，优先复用而非重写。

## 删除策略（旧 homework）

在合并新代码前，Agent 必须逐一删除：
- `RecordCard.vue` 的 homework 类型分支
- `RecordDetail.vue` 的 homework-detail section
- `RecordList.vue` 的 homework 分类 + loadHomeworkRecords
- `types/index.ts` 的 `RecordItem.homeworkInfo`
- CSS 中 `.card-task-icon.homework-task`、`.status-tag.homework`

> 删除后执行 `npm run build` 确保无 dangling references。
