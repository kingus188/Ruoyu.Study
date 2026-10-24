# 教师作业任务

教师为管辖学生创建通用作业、周期性打卡与背单词计划，并从“作业”一级页查看、批阅任务。Homework 拥有作业与提交；词汇计划的参数、进度与控制权由 Student 中的 Vocabulary Learning 拥有。词汇编排合同见[教师背单词计划](../Vocabulary/TeacherVocabularyPlans.md)，通用作业权限、批阅与图片批注见[一次性作业查询与批阅](./NormalHomeworkReview.md)。

## 列表与创建入口

`RecordList.vue` 通过 `useHomework.fetchTeacherTasks` 读取当前学生的 `GET /api/homework?studentId=...&page=...&size=...`。BFF 校验教师管辖关系，不按任务创建教师隔离；页面请求不带学科过滤。状态分组及数量针对当前已加载的一页：已提交的 Normal 为“待批阅”，待提交的 Normal、打卡任务和进行中或未知状态的词汇计划为“进行中”，已批阅的 Normal 和完成/结束的词汇计划为“已批阅”。换学生或退出后重置为“全部”。

列表返回可空的 `thumbnailImagePath` 字段；当前 `HomeworkCard` 使用文本、进度与分数布局。列表缺少的 Normal 提交图片数、分数及当前学生打卡进度由独立详情请求补充；其取消信号与代次随列表失效，迟到结果不得回写。词汇计划按当前页 planId 批量读取参数和统计，不捏造缺失统计。

“新建任务”位于页头，在手机上同样可见。`CreateTaskModal` 使用 `BaseDrawer`，桌面宽 560px、高度不超过 760px 或 90vh；切换类型保持外框稳定，正文内部滚动，底部固定“取消 / 创建任务”。完整视觉规则由[前端规格](../../../frontend/docs/frontend-spec.md)维护。

## 创建规则

- 学生来自 `useAuth.students`，以两列方形复选框选择，可多选。打开时若没有保留的选择，默认勾选顶栏当前学生；关闭再打开保留选择，全部创建成功后清空。背单词类型排除已有进行中计划的学生并提示。
- 学科来自 `teacherSubjects`；仅一科时自动选择，多科时要求显式选择。未选学生、学科或必填参数时不可提交。
- 通用作业填写标题、可选“详情及要求”、批阅方式及可选截止日期。详情要求去除首尾空白后最多 2000 字符。截止日期只选择日，提交时转换为浏览器本地当天 `23:59:59.999` 对应的 ISO 时间。
- 批阅方式为 `Percentage`、`Points` 或 `CommentOnly`。默认分数制满分 100；分数制满分 0.01–10000，最多两位小数。学生提交前可见批阅方案。
- 打卡任务填写标题、可选详情要求、`periodDays >= 1` 与严格 `yyyy-MM-dd` 的 `startDate`。当前创建界面不提供旧设计中的窗口宽限或评分模式字段。
- 提交中通过按钮禁用和入口检查阻止重复提交。Normal 多学生逐人创建，单个失败不中断其他学生；部分失败保留结果面板并移除已成功学生，重试只创建失败学生。打卡任务一次批量创建。
- 全部成功后提示创建人数，发出 `created` 刷新列表，清空表单并关闭；部分或全部失败保持弹窗，标题下方展示逐人结果与错误。相同学生和标题允许再次布置，前端不将其作为去重键。

背单词类型的预检、operationId 幂等续做和逐人结果见[教师背单词计划](../Vocabulary/TeacherVocabularyPlans.md)。

## HTTP 边界

前端统一使用 `useAuth.apiFetch` 请求 Teacher Portal BFF；浏览器不直接请求 Homework。教师身份由 JWT 确认，teacherId/reviewerId 由 BFF 注入，客户端字段不能授予权限；学生输入经 Student 校验并规范为 canonical ID。共同管辖同一学生的教师权限相同，创建教师仅为审计事实。

| 方法 | BFF 路径 | 用途 |
|---|---|---|
| POST | `/api/homework` | 为单个学生创建 Normal |
| GET | `/api/homework?studentId=` | 当前学生统一任务列表 |
| GET | `/api/homework/{id}` | Normal 详情与管理/批阅权限 |
| POST | `/api/homework/{id}/review` | 创建或覆盖当前批阅 |
| POST | `/api/homework/{id}/annotations` | 保存原图当前批注 |
| GET | `/api/homework/{id}/annotation-source` | 读取批改原图 |
| PUT / DELETE | `/api/homework/{id}` | 修改/删除 Normal |
| POST | `/api/admin/homework/periodic` | 批量创建 PeriodicCheckIn |
| GET | `/api/admin/homework/{id}/students-progress?studentId=` | 当前管辖学生的进度 |
| GET | `/api/admin/homework/{id}/student-calendar?studentId=` | 当前学生每日提交与图片路径 |
| GET | `/api/admin/homework/teacher/periodic-tasks` | 保留的教师批次查询；非当前作业页数据入口 |

Normal 创建载荷为 `studentId`、`subject`、`title`、可选 `assignmentInstructions`、`gradingType`、分数制 `maxScore` 与可选 `deadline`；成功返回 `{ success: true, data: { homework_id } }`。打卡载荷为 `studentIds`、`subject`、`title`、可选 `assignmentInstructions`、`periodDays`、`startDate`，成功直接返回 `{ homework_ids: [...] }`。进度成功响应直接为数组，日历成功响应直接为对象；不能一律按统一信封解析。

日历对象包含 `requiredDays`、`windowStart`、`windowEnd`、`submissions`；每日项包含 `date`、`status`（`submitted` / `absent`）、`imageCount` 和 `imagePaths`。批次使用 `representativeHomeworkId`，服务在批次内定位该学生的作业；BFF 不返回未管辖学生的数据。

错误使用 `{ success: false, errorCode, message }`；前端通过 `getHomeworkErrorMessage` 将 `HOMEWORK_*` 映射为提示，未知错误保留安全的回退文案。无学生、学科越界、无效天数/日期、非法 JSON 或冲突重复字段由对应校验拒绝；BFF 不因前端已校验而省略鉴权与最终校验。下游业务规则见 [Homework 服务规格](../../../../services/ruoyu.homework/docs/modules/Homework/02-SPEC.md)。

## 打卡进度与照片

点击打卡卡片打开 `TaskProgressModal`，先读取学生进度并默认选择返回的第一名，再由 `StudentCheckInCalendar` 查询其日历。姓名缺失时从已加载学生列表反查，仍缺失时显示编号。进度与日历在同一个弹窗内展示，无需中转页面。

“学生进度”逐行显示姓名、已打卡/要求天数、进度条与完成率，单学生也保留一行；点击切换当前日历。日历按窗口覆盖的完整月份逐月展示、周一起始并前置占位；窗口外淡化，窗口内未来日期虚线显示，今天描边。仅已提交且有照片的日期可点击；教师只读查看，没有“今日签到”操作。最后提交日不在进度行展示。

图片路径转为 `/api/image?path=...&size=full`，中等缩略图用于渐进占位，复用 `ImagePreview`。批注与完成批阅是独立写操作，见[一次性作业查询与批阅](./NormalHomeworkReview.md)。

## 验证

沿用[前端验证入口](../../../../../tests/frontend/README.md)中的 Node/Vue 工具，在仓库根运行：

```bash
node --test tests/frontend/teacher-list-pages.test.cjs tests/frontend/teacher-vocabulary-assign-adjust.test.cjs tests/frontend/teacher-vocabulary-progress.test.cjs
```

后端教师管辖授权及请求归一化由 `backend/Tests` 中 Homework 测试覆盖；前端替身不代表部署验收。教师前端目录执行 `npm run build`；仓库检查使用 `./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e`，其中真实数据库/S3 测试需要任务自有实例。验证时检查手机与桌面列表分组、创建默认学生、部分失败重试、固定底部操作、逐人进度和跨月日历；测试结果保留在测试输出与 PR，不写入本能力文档。
