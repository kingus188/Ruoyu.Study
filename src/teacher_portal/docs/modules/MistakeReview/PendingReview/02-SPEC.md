# 待审核列表 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：获取待审核上传记录列表（分页，按科目过滤）
- [ ] FR-02：获取待审核错题条目列表（分页，含缩略图，按科目过滤）
- [ ] FR-03：科目权限过滤（仅返回教师负责的科目）
- [ ] FR-04：科目筛选 UI 包含"全部"选项，允许查看所有授权科目的待审核条目
- [ ] FR-05：AI 根因分析完成后，待审核列表自动局部刷新对应条目的根因（不依赖详情抽屉是否打开）

## 详细的验收标准

### AC-FR-01：上传记录列表
- Given 教师有科目 [1,2]，Mistake Service 返回科目 1 的待审核记录
- When 调用 GET /api/mistake/pending-reviews
- Then 返回分页结果，每条包含 sourceUploadId、subject、pendingCount

### AC-FR-02：条目列表
- Given 教师有科目 [1]，Mistake Service 返回待审核条目
- When 调用 GET /api/mistake/pending-items
- Then 返回分页结果，每条包含 id、thumbnailUrl、imageUrl、description(rootCause)

### AC-FR-03：科目权限
- Given 教师有科目 [1,2]，请求 subjects=99
- When 调用 GET /api/mistake/pending-items?subjects=99
- Then 交集为空，返回空列表

### AC-FR-04：全部科目选项
- Given 教师有科目 [1,2]，科目筛选条显示"全部"按钮 + 各科目按钮
- When 点击"全部"按钮
- Then 前端不传 subjects 参数，后端返回教师所有授权科目的待审核条目
- When 点击某个具体科目按钮
- Then 前端传 subjects=该科目，后端仅返回该科目的待审核条目

### AC-FR-05：列表自动局部刷新根因

**场景 A：关闭详情后 Job 完成**
- Given 教师在审核详情（ReviewDetail）中触发了 AI 重新分析根因
- And Job 处于 Running 状态
- When 教师关闭详情抽屉，返回待审核列表
- And 后端 Job 完成为 Done
- Then 列表级 `onJobDone` 监听器触发，就地更新 `recordList` 中对应条目的 `description` 和 `rootCause`
- And 列表卡片立即显示新的根因文本（无需手动刷新）
- And 不改变列表项顺序
- And 显示 toast 提示"AI 重新分析成功"

**场景 B：多个 Job 并发完成**
- Given 教师对 item A 和 item B 分别触发了 AI 重新分析
- And 两个 Job 都处于 Running 状态
- When Job A 先完成
- Then 列表中 item A 的根因立即更新，item B 不受影响
- And 显示 toast 提示"AI 重新分析成功"
- When Job B 随后完成
- Then 列表中 item B 的根因立即更新
- And 显示 toast 提示"AI 重新分析成功"

**场景 C：Job 失败**
- Given 教师触发了 AI 重新分析
- When Job 完成为 Failed
- Then 列表级 `onJobDone` 监听器触发，显示 toast 提示"AI 重新分析失败"
- And 列表中对应条目的根因保持不变（不被清空）

**场景 D：页面刷新后恢复**
- Given 教师有处于 Running 状态的 Job
- When 教师刷新浏览器页面，进入待审核列表
- Then RecordList `onMounted` 调用 `loadActiveOnMount()` 恢复活跃 Job
- And 5 秒轮询继续进行
- When Job 完成
- Then 同场景 A，列表自动刷新

**场景 E：详情抽屉打开时 Job 完成**
- Given 教师在审核详情（ReviewDetail）中，Job 完成
- Then ReviewDetail 自身的 `onJobDone` 回调更新详情页根因
- And 列表级 `onJobDone` 也同时更新 `recordList`（双重保障）
- And 不产生重复 toast（详情页的 toast 优先，列表级跳过 toast）

## 非功能需求

- pending-reviews 分页：默认 pageSize=10，最大 50
- pending-items 分页：默认 pageSize=20，最大 100
- pending-items 先获取全部再内存分页 [待优化]
- `useReanalyzePolling` 为模块级单例，RecordList / ReviewDetail / RecordDetail 共享同一轮询实例

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 PendingItems 相关测试
- 前端：list-level `onJobDone` + `loadActiveOnMount` 为纯前端逻辑，无需 UT（依赖浏览器 IntersectionObserver / fetch）
