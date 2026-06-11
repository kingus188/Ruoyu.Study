# Agent Annotation Resolution Audit

## 1. 本轮任务范围

基于 `docs/AgentReviewNotes.md` 中人工批注的 5 条审计记录（REV-01 ~ REV-06，无 REV-03），对 `teacher_portal` 项目的代码、测试和正式文档执行闭环整改。

## 2. 启动校验结果

| 校验项 | 结果 |
|--------|------|
| 目标项目路径存在 | 通过：`/Users/phil/Code/git/Ruoyu.Study/teacher_portal` |
| 批注文档存在且可读取 | 通过：`docs/AgentReviewNotes.md` |
| 正式 docs 根目录存在 | 通过：`docs/` 含 README.md 及 overview/modules/database/Integration/development 子目录 |
| 批注中代码路径可定位 | 通过：AuthController.cs、MistakeController.cs、MistakeControllerTests.cs 均存在 |
| 工作区未提交改动 | 存在（前 4 轮文档生成），与本轮任务无关，未回退 |
| 禁改区域 | REV-01 人工明确要求"暂时不要修改" |
| 批注总表已建立 | 通过：5 条批注全部入表 |

## 3. 批注总表

| 批注编号 | 来源审计文档位置 | 关联功能点/模块 | 当前状态 |
|----------|------------------|-----------------|----------|
| REV-01 | AgentReviewNotes.md 第 37 行 | Auth/SendSmsCode | 已完成（按批注要求跳过） |
| REV-02 | AgentReviewNotes.md 第 46 行 | Auth/SsoLogin | 已完成 |
| REV-04 | AgentReviewNotes.md 第 55 行 | MistakeReview/PendingReview | 已完成 |
| REV-05 | AgentReviewNotes.md 第 64 行 | MistakeReview/ReviewAction | 已完成 |
| REV-06 | AgentReviewNotes.md 第 73 行 | MistakeReview/ReviewAction | 已完成 |

## 4. 每条批注的处理记录

### REV-01: SendSmsCode 占位实现

- **批注原文摘要**：占位实现，现在暂时不要修改这里
- **解读后的整改目标**：跳过，不做任何修改
- **已核查的证据**：AuthController.cs 中 SendSmsCode 方法为占位实现
- **根因判断**：非缺陷，人工明确要求暂不修改
- **实际修改项**：无
- **同步更新的正式文档**：无
- **验证命令**：无
- **结果摘要**：按批注要求跳过，未做任何修改

### REV-02: SSO XSS 风险

- **批注原文摘要**：需要用更安全和现代的方式来处理
- **解读后的整改目标**：消除 SSO 返回 HTML 中 Token 直接拼接进 JS 字符串的 XSS 风险
- **已核查的证据**：
  - `AuthController.cs` 原代码使用 `$"localStorage.setItem('teacherAuthToken', '{accessToken}')"` 将 Token 直接嵌入 JS 字符串
  - 若 Token 含 `');</script><script>alert('XSS')` 等特殊字符，可逃逸脚本上下文
- **根因判断**：Token 值通过 C# 字符串插值直接嵌入 JS 字符串字面量，未做任何转义，属于 XSS 注入漏洞
- **实际修改项**：
  - `backend/Controllers/AuthController.cs`：将 Token 注入方式从字符串插值改为 `System.Text.Json.JsonSerializer.Serialize` + `JSON.parse` 方式
  - 移除不再需要的 `userInfoJson` 变量
  - 新的 HTML 返回格式：所有动态数据序列化为 JSON 对象，由 `JSON.parse` 解码后写入 localStorage
- **同步更新的正式文档**：
  - `docs/modules/Auth/SsoLogin/03-DESIGN.md`：更新数据流描述和关键设计决策，说明 JSON.parse 方式的安全性理由
- **实际执行的验证命令**：`dotnet test` — AuthControllerTests.Sso_WithValidTokenAndTeacherRole_ShouldReturnHtml 通过
- **结果摘要**：XSS 漏洞已修复。JSON 序列化自动转义 `</` 为 `<\/`，防止提前闭合 `<script>` 标签；`JSON.parse` 确保数据不经过 JS 字符串字面量上下文

### REV-04: pending-items 内存分页

- **批注原文摘要**：需要实现分页
- **解读后的整改目标**：将 PendingItems 从"获取全部数据后内存分页"改为基于 PendingCount 的服务端分页
- **已核查的证据**：
  - 原代码 `GetPendingReviewUploadsAsync(Page=1, Size=100)` 获取最多 100 个上传
  - 对每个上传调用 `GetMistakeItemsByUploadAsync` 获取全部条目
  - 过滤 + 去重后在内存中 `.Skip().Take()` 分页
  - gRPC API 不支持条目级分页，但 `PendingReviewUploadDto` 有 `PendingCount` 字段
- **根因判断**：gRPC API 仅支持上传级分页，不支持条目级分页；原实现为获取全部条目后内存分页，数据量大时性能差
- **实际修改项**：
  - `backend/Controllers/MistakeController.cs`：
    1. 使用 `PendingCount` 求和计算总数，避免获取全部条目仅为了计数
    2. 跳过当前页之前的上传（`itemsSkipped + upload.PendingCount <= skipCount`），不发起 `GetMistakeItemsByUploadAsync` 调用
    3. 仅获取当前页范围内上传的条目
    4. 收集到足够条目后提前终止遍历
    5. 上传获取改为分页循环（uploadPageSize=50），避免单次请求过大
- **同步更新的正式文档**：
  - `docs/modules/MistakeReview/PendingReview/03-DESIGN.md`：新增"分页策略"章节，详细说明基于 PendingCount 的服务端分页机制及其限制
  - `docs/modules/MistakeReview/PendingReview/04-TASKS.md`：TASK-02 状态从 `to_fix` 更新为 `implemented`，验收标准更新
- **实际执行的验证命令**：`dotnet test` — 所有 PendingItems 相关测试通过
- **结果摘要**：分页已优化。总数基于 PendingCount 近似值（限制已写入文档），不再获取全部条目。跳过无关上传减少 gRPC 调用

### REV-05: 批量审核测试被 Skip

- **批注原文摘要**：需要移除 skip 并且修改为可以测试通过
- **解读后的整改目标**：确保所有被 Skip 的测试已更新并可测试通过
- **已核查的证据**：
  - 当前代码中已无 `Skip` 属性标记的测试
  - 6 个原被 Skip 的测试中，3 个已被替换为新的测试名，3 个保留但已无 Skip 标记
  - 测试文档 `05-TESTS.md` 仍列出"被跳过的测试"章节，测试名与代码不完全对应
- **根因判断**：Skip 标记已在之前的迭代中移除，但测试文档未同步更新
- **实际修改项**：
  - `test/TeacherWebApi.Tests/MistakeControllerTests.cs`：
    - 添加构造函数默认 mock 设置（GetSubjectsByUserId 返回全部科目、GetMistakeItemAsync 返回 Subject=1 的条目），确保现有测试通过 REV-06 新增的权限校验
    - 更新已有 GetMistakeItemAsync mock 返回值，添加 Subject=1
    - 更新 PendingReviewUploadDto 添加 PendingCount 字段
  - `docs/modules/MistakeReview/ReviewAction/05-TESTS.md`：移除"被跳过的测试"章节，新增科目权限校验测试（UT-13 ~ UT-19）
  - `docs/modules/MistakeReview/ReviewAction/04-TASKS.md`：TASK-02 状态从 `to_fix` 更新为 `implemented`
- **同步更新的正式文档**：同上
- **实际执行的验证命令**：`dotnet test` — 116 个测试全部通过，0 失败，0 跳过
- **结果摘要**：所有测试已可正常运行并通过。Skip 标记已在之前迭代移除，本轮补充了权限校验相关的 mock 设置和文档同步

### REV-06: 审核权限校验缺失

- **批注原文摘要**：需要添加科目权限校验
- **解读后的整改目标**：ReviewItem 和 BatchReview 在执行审核前校验教师是否有权审核该科目的错题
- **已核查的证据**：
  - `MistakeController.cs` 中 ReviewItem 和 BatchReview 方法未校验科目权限
  - `TeacherDbService.GetSubjectsByUserId` 已存在，返回教师的科目列表
  - 教师科目模型为 subjects 1-9
  - 任何认证教师可审核任何科目的错题，属于越权漏洞
- **根因判断**：审核接口缺少科目权限校验，教师可越权审核非自己负责科目的错题
- **实际修改项**：
  - `backend/Controllers/MistakeController.cs`：
    - ReviewItem：新增科目权限校验逻辑（请求有 Subject 时直接校验；无 Subject 时通过 GetMistakeItemAsync 获取科目后校验）
    - BatchReview：新增科目权限校验逻辑（Items 有 Subject 时直接校验；Ids-only 时通过 GetMistakeItemAsync 获取科目后校验）
    - GetTeacherSubjects 方法添加 null 合并操作符，防止 mock 返回 null 时 NullReferenceException
  - `test/TeacherWebApi.Tests/MistakeControllerTests.cs`：新增 7 个权限校验测试
- **同步更新的正式文档**：
  - `docs/modules/MistakeReview/ReviewAction/03-DESIGN.md`：新增"科目权限校验"章节，详细说明校验规则和失败处理
  - `docs/modules/MistakeReview/ReviewAction/04-TASKS.md`：新增 TASK-03（科目权限校验），状态 `implemented`
  - `docs/modules/MistakeReview/ReviewAction/05-TESTS.md`：新增 UT-13 ~ UT-19 权限校验测试
- **实际执行的验证命令**：`dotnet test` — 116 个测试全部通过
- **结果摘要**：科目权限校验已实现。ReviewItem 无权限时返回 `{ success: false, message: "您没有该科目的审核权限" }`；BatchReview 无权限时将该条目标记为 failed

## 5. 正式文档同步记录

| 文档路径 | 同步原因 | 更新摘要 |
|----------|----------|----------|
| `docs/modules/Auth/SsoLogin/03-DESIGN.md` | REV-02 代码修复改变了 Token 传递方式 | 数据流从"localStorage + redirect"改为"JSON.parse + localStorage + redirect"；设计决策从"HTML+JS 方式传递 Token"改为"JSON.parse 方式传递 Token"，补充安全性理由 |
| `docs/modules/MistakeReview/PendingReview/03-DESIGN.md` | REV-04 代码修复改变了分页策略 | 新增"分页策略"章节，说明基于 PendingCount 的服务端分页机制、上传级跳过、提前终止和限制 |
| `docs/modules/MistakeReview/PendingReview/04-TASKS.md` | REV-04 任务完成 | TASK-02 状态从 `to_fix` 更新为 `implemented`，验收标准更新 |
| `docs/modules/MistakeReview/ReviewAction/03-DESIGN.md` | REV-06 代码修复新增了权限校验 | 新增"科目权限校验"章节，说明校验规则、无科目教师处理、有/无 Subject 时的校验方式、权限不足时的返回值 |
| `docs/modules/MistakeReview/ReviewAction/04-TASKS.md` | REV-05/REV-06 任务完成 | TASK-02 状态从 `to_fix` 更新为 `implemented`；新增 TASK-03 科目权限校验 |
| `docs/modules/MistakeReview/ReviewAction/05-TESTS.md` | REV-05/REV-06 测试更新 | 移除"被跳过的测试"章节；新增 UT-13 ~ UT-19 科目权限校验测试 |

## 6. 未完成或暂时跳过的批注

无。所有 5 条批注均已处理完毕。

## 7. 风险与待人工复核事项

1. **PendingCount 准确性**：REV-04 的分页总数基于 `PendingReviewUploadDto.PendingCount` 求和，若 gRPC 服务返回的 PendingCount 与实际待审核条目数不一致（如去重差异），分页元数据可能略有偏差。已将此限制写入 `docs/modules/MistakeReview/PendingReview/03-DESIGN.md`。
2. **BatchReview 权限校验性能**：当使用 Ids-only 模式（无 Subject）时，BatchReview 需对每个条目调用 `GetMistakeItemAsync` 获取科目信息，增加了 gRPC 调用次数。建议前端优先使用 Items 模式（带 Subject）。
3. **REV-01 SendSmsCode 占位实现**：人工批注要求暂不修改，后续需跟进实现。
