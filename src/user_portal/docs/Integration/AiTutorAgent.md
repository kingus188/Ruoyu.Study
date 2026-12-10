# AI Tutor Agent 接入方案

> 文档性质：已确认的目标方案与当前接入合同。第 9 节描述本地源码已接入的身份、会话、SSE、执行与文字辅导记忆能力，不表示已经部署。数据归属与架构选择以 [ADR-0029](../../../../docs/adr/0029-student-scoped-ai-tutor-state.md) 为准。
>
> 页面行为见 [Conversation](../modules/AiTutor/Conversation.md)，识题/解题及旧无状态调用见 [JSON / chat adapter](../modules/AiTutor/JsonAdapter.md)。任何本地实现与测试结果均不能作为线上已具备能力的证明。

## 1. 目标与边界

以学生为 Agent 状态的归属主体，接通基础学习背景、持久会话、历史读取、执行控制与长期记忆。User Portal 继续验证登录与学生访问权限，AI Tutor 管理自身会话、执行和辅导记忆。

This integration retains the existing identity system and business data ownership. Student-authorized mistake tools support guided review. Mistake access from tutoring sessions is read-only. Model selection, provider fallback and quotas continue through AI Tutor's existing implementation. The tool boundary is defined in [Mistake reading and tutoring](../modules/AiTutor/LearningTools.md).

## 2. 实施前基线

以下是 2026-11-02 的代码核验快照，不代表部署状态：

| 位置 | 已核实实现 |
|---|---|
| Ruoyu.Study `56534f00` | 答疑请求提交 `messages`、`reasoning`，可选 `model`；后端只投影这些允许字段，不转发登录凭据，也不提供学生归属或会话 ID |
| Ruoyu 页面 | 历史只在页面内存中；正常流结束且有可用回答时提交本地回合；学生、账号或页面切换会清理上下文 |
| AI Tutor `93079e7137bad22c393ff2da0de2f261549b3c41` | Pi Harness 执行答疑，经 AI SDK 调用 OpenAI 兼容模型；支持 `X-Agent-Owner`、持久会话、历史读取与执行检查点；响应为文本或 NDJSON |
| AI Tutor 工具和记忆 | 当前答疑适配层明确拒绝工具调用；上述会话与检查点不能视为长期记忆已实现 |

Ruoyu 代码证据：[请求投影](../../backend/WebApi/Services/AiTutorJson.cs)、[上游调用](../../backend/WebApi/Services/AiTutorChatClient.cs)、[前端历史与流处理](../../frontend/src/composables/useAiTutor.ts)、[学生授权](../../backend/WebApi/Services/StudentAuthorizationService.cs)。外部 AI Tutor 的基线来自该版本的 `docs/api.md`、`docs/architecture.md` 及对应实现；实施时须重新核对实际候选版本。

AI Tutor 当前已演进为私有后端服务。旧版适配文档中的公共网页入口和版本约束只适用于原兼容组合；新接入必须核实私有监听器或来源受限的 Ruoyu 入口，不能照搬旧部署说明。

## 3. 身份与基础背景

### 3.1 归属解析

浏览器提交当前选择的 `studentId`。User Portal 从已验证 JWT 取得账号，复用现有学生查询与授权能力，确认账号可访问该学生后，才生成或映射稳定的学生归属。

- 归属标识必须带应用范围，跨请求、重新登录及服务重启保持稳定；不得使用姓名、会话 ID 或随机的单次请求 ID 代替。
- `X-Agent-Owner` 由受信任后端设置。忽略浏览器自行提供的该请求头，不转发任意归属值。
- JWT、Cookie、密码及账号关联列表不进入 AI Tutor 请求或模型提示词。
- 基础资料以服务端查询结果为准。关联查询失败不得回退到浏览器资料或跳过鉴权。
- 所有历史、执行与记忆操作重新校验当前关联。学生切换、退出登录和权限变更后，旧页面不能继续操作原学生状态。

### 3.2 数据分层

| 信息 | 使用位置 | 规则 |
|---|---|---|
| 学生归属标识 | AI Tutor 存储与操作权限边界 | 必传，供服务关联，不要求暴露给模型 |
| `studentId` | Ruoyu 请求与授权边界 | 浏览器选择值只用于定位，后端验证后才能使用 |
| 年级 | 模型辅导背景 | 从 Student 读取；未设置时明确缺失，不推算年龄或能力 |
| 可选称呼 | 模型交流背景 | 仅作为称呼，不充当数据键或能力证据 |
| 当前学科 | 模型辅导背景 | 有明确上下文时提供；开通学科不等于本题学科 |
| 问题、图片 | 本轮生成输入 | 沿用现有校验、大小限制和安全显示规则 |
| 相关学情摘要与记忆 | 模型个性化上下文 | 仅加载当前学生且与本次辅导相关的信息，记录来源与时效 |

服务端归属信息与模型可见背景分别传递。当前请求投影与 AI Tutor schema 均须显式扩展；只在浏览器增加字段不会形成有效接入。具体字段编码由两端实现共同固定并同步本文，不额外传递无关学生资料。

## 4. 会话与执行

### 4.1 会话历史

1. 首轮请求携带经验证的学生归属与当前消息，由 AI Tutor 创建会话并返回会话 ID。
2. 后续请求携带同一归属、会话 ID 和本轮用户消息，由 AI Tutor 读取完整历史。复用已有 `conversationId`、`X-Conversation-Id` 与按归属读取历史的能力。
3. Ruoyu 提供该学生的历史列表、详情和继续对话入口；浏览器通过 Ruoyu 访问，不直接控制 AI Tutor 的归属头。
4. 已完成回合与原图按会话保存；失败、取消和部分回答不进入完整历史，也不混入下一轮完成上下文。
5. 未完成内容可作为执行记录展示，必须带有未完成状态。只显示思路摘要而无有效答案，不算完成。
6. 不静默截断历史或丢弃原图。合并后的上下文超过既有预算时明确失败；压缩策略若另行引入，须定义独立契约。
7. 同一学生下不同会话的原始消息分别隔离；跨会话可复用的内容通过有来源的长期记忆提供。

### 4.2 执行控制

每次生成具有独立执行标识，并关联所属学生、会话和本轮输入。执行标识的对外形式及查询、停止、恢复路由在实施时与 AI Tutor 的检查点接口共同固定，不把当前 SDK 内部 ID 直接当作已发布合同。

| 操作或情况 | 目标语义 |
|---|---|
| 主动停止 | 取消对应执行，释放上游资源；保留已收到内容为未完成，不能自动恢复 |
| 连接断开 | 页面交付失败不证明生成失败或成功；查询持久执行状态后再决定展示或恢复 |
| 重新进入会话 | 从服务端读取已完成历史及可用执行状态，不依赖旧页面内存 |
| 显式恢复 | 校验归属、执行和原输入；根据检查点恢复或复用已完成结果，不将其伪装成新的一轮 |
| 生成完成但历史提交失败 | 不能返回完成事件；明确报告失败，重试优先复用已完成结果，避免重复生成 |
| 并发操作同一会话 | 不允许完成历史相互覆盖；沿用并验证 AI Tutor 的活动回合锁与版本检查 |

浏览器自动重连、网络重试和页面刷新均不得自动重放生成请求。恢复不承诺从同一个模型 token 继续，也不承诺上游模型只调用一次；当前 AI Tutor 的重启恢复需要显式使用原会话与原输入，不能宣称后台会自动续跑。

## 5. SSE 契约

### Multi-image turns

A batch uses consecutive `user` messages, one original image per message, with
the question text on the last message. For multiple images the request includes
`turnSize` (integer 1–9), declaring how many trailing user messages belong to
this turn. The BFF validates and forwards this field; single-image and text-only
requests retain their existing shape. Saved chat sends only the current batch
with the conversation ID. AI Tutor appends the entire batch atomically and
continues to reject altered history prefixes. Every image remains an ordinary
source message for model input and saved history.

An unfinished batch execution returns `inputs` containing all current user
messages instead of duplicating its last image in `input`. Single-message
executions retain `input`. The BFF projects only validated user messages; the
frontend restores all pending images and resumes the same execution explicitly.
Deploy AI Tutor with [its multi-image and recovery change](https://github.com/kingus188/ai-tutor/pull/26)
before the BFF and frontend. This requires no database migration. Verify the
provider's conversation tests, Portal chat/state tests and
`tests/frontend/ai-tutor.test.cjs` together.

### 5.1 请求和转发

沿用聊天入口与 `POST + application/json`，浏览器使用既有 `apiFetch`、JWT 和 `AbortSignal`，通过 `fetch` 读取响应。Ruoyu 向 AI Tutor 请求 `text/event-stream`；AI Tutor 将模型和 Pi 事件转换成业务 SSE，Ruoyu 验证响应类型后流式转发。

保留现有网关关闭缓冲与压缩、响应禁止缓存和变换、连接与输出等待预算以及取消释放行为。变更后的预算必须与所有网关逐段对齐。SSE 不代替鉴权，也不提供自动恢复或模型完成保证。

### 5.2 最小事件集合

| SSE 事件 | 含义 |
|---|---|
| `reasoning` | 可用的思路摘要片段；仅显示，不进入完整历史或长期记忆来源 |
| `text` | 答案片段，页面按顺序追加 |
| `done` | 生成正常完成，且本轮会话历史已成功提交 |
| `error` | 生成、执行冲突或历史保存等明确失败；仅返回稳定错误码和安全消息 |

事件数据使用 JSON；事件和字符可以跨任意网络分块。接收端须正确处理流式 UTF-8、SSE 空行分隔、多行 `data`、换行差异和注释，不把一次网络读取等同于一个事件。需要在输出前提供会话和执行标识；传递方式随两端 wire 合同固定，禁止仅靠进程内状态关联。

只有 `done` 能使前端把本轮标为完成；HTTP 200、EOF 或已有部分文字均不能代替。`error` 或缺失 `done` 时保留已有显示并标为未完成。`done` 确认的是执行和保存完成，不证明答案正确。

首段输出前失败继续使用适当 HTTP 状态与安全 JSON 错误；输出开始后通过 SSE `error` 表示失败，不能再伪造新的 HTTP 成功或错误响应。连接已不可写时由执行状态查询补足判断。

识题、结构化解题和历史查询仍使用普通 JSON。SSE 的变化不要求把所有 API 都改成流式接口。

## 6. 长期记忆

AI Tutor 按学生归属保存与辅导相关的长期记忆，与原始历史、执行检查点分别管理。第一版围绕有证据的学习偏好、知识掌握情况和反复出现的错误提炼信息，不建设无关个人画像。

- 模型负责提炼、更新建议和相关性选择；确定性代码负责归属隔离、结构校验和写入约束。
- 每条记忆记录来源会话或授权学习记录、更新时间及事实或推断性质；不得把单次答错直接变为确定的能力结论。
- 未完成回答和思路摘要不作为已确认记忆来源。来源被更正或删除时，相关记忆支持更正、删除或失效，不能在下次提炼时无依据恢复。
- 每次仅加载相关记忆，并受上下文预算约束，不把全部聊天记录当作长期记忆注入。
- 学生档案和既有业务记录仍由各业务服务管理。读取学情摘要须使用已授权的数据能力，不因存在学生标识就默认开放所有学习数据。
- 记忆不得直接改写学生档案、作业成绩或业务学习状态；用户更正与后续有效证据能够修订推断。

具体记忆结构、提炼触发和失效策略随该阶段的实现合同落实。自动保留期限、学生删除后的跨系统清理和既有账号历史迁移不能凭本方案猜测；相关能力进入实施范围时必须先明确对应生命周期规则。

## 7. 实施顺序与兼容

| 阶段 | 交付范围 | 进入下一阶段的验证条件 |
|---|---|---|
| 1. 身份与背景 | 后端学生授权、稳定归属、可信基础资料和两端字段契约 | 多账号、多学生访问正确；伪造归属、失效关联及跨学生访问被拒绝 |
| 2. 持久会话 | 创建、历史列表、详情与续聊；页面离开后可重新找回 | 刷新、重新登录和服务重启后历史正确；取消和失败不污染完整历史 |
| 3. SSE 与执行控制 | 事件解析、完成确认、执行标识、状态查询、停止和显式恢复 | 分块、断连、保存失败、并发和重启恢复语义明确且无自动重放 |
| 4. 长期记忆 | 有来源的记忆提炼、相关性加载、更正、删除与失效 | 归属和来源可核对，错误推断可修订，学生切换无信息串用 |

上述阶段是实施切分与验收边界，不是完成状态记录。实际工作项与执行进度使用实施 Issue 管理，不写入待决设计文件。

AI Tutor 先兼容原文本 / NDJSON 和新 SSE，再更新 Ruoyu 的后端与前端。通过明确的请求协商选择格式，不能在 SSE 解析失败时把数据当普通回答继续拼接。旧无状态请求继续按其原合同处理，不自动启用历史保存或新归属映射。

回滚保留已保存的会话、执行和记忆，不因旧客户端不读取而删除数据。需记录实际部署的两端版本与网关配置；本地验证、测试环境结果和生产验收分别记录。

## 8. 验证策略

- 复用现有 .NET 边界测试与前端 Node 测试，覆盖授权归属、可信字段投影、SSE 任意分块、终止状态和页面切换竞态。
- AI Tutor 复用现有模型、会话、持久化及重启测试，增加 SSE、执行控制与记忆的相应覆盖；使用模拟供应商核对协议，不把模拟结果当作真实模型验收。
- 跨服务验证至少覆盖跨学生访问、同学生多账号、权限撤销、历史恢复、原图追问、停止、断连、保存失败、并发及重复恢复请求。
- 最后在授权的实际部署链路验证登录、流式输出、历史和相关记忆；分别记录模型回答质量与传输、存储成功，不能只凭 HTTP 200 宣布完成。

仓库文档检查：`python3 tests/documentation/check_docs.py`。实施后执行 [当前适配器验证命令](../modules/AiTutor/JsonAdapter.md#verification-and-operator-smoke-procedure)、目标前端实际构建命令，以及 AI Tutor 自身的测试、类型检查、构建和 API 验证；新增契约的测试命令在实现时同步。

## 9. 当前实现合同

### 学生归属与请求

学生页面通过 `?studentId=<所选学生 ID>` 访问答疑、历史和执行操作。BFF 逐请求复用 `StudentAuthorizationService.ResolveAsync` 读取可信学生资料并验证关联，失败返回 403，不访问 AI Tutor。浏览器传入的归属头或背景字段不可信，也不直接转发。

BFF 设置 `X-Agent-Owner: ruoyu:student:<SHA-256>`，摘要输入是服务端返回的规范学生 ID 转小写后的 UTF-8；同一学生的授权账号得到同一归属。该映射不是匿名性或服务认证承诺，部署间不得随意改变规则。

Chat JSON projects only `messages`, `reasoning`, optional `model`, UUID
`conversationId` and optional `turnSize` before the BFF appends `studentContext`.

背景仅含有效 `grade`、完整 `gradeName` 和最多 100 码点的可选 `displayName`，不携带账号关联列表、JWT、Cookie 或服务凭据。AI Tutor 接收可选背景并作为数据加入辅导提示词，不从年级推断能力。

没有 `studentId` 的旧聊天继续按原合同无状态运行，不允许携带 `conversationId`。识题、结构化解题、模型列表保持原有认证和 JSON 合同。学生页面固定使用学生归属模式，不自动降级到旧格式。

### 路由与状态

以下路由均位于 `/api/ai-tutor/tutoring`，历史和执行操作必须提供 `studentId`；BFF 只访问 AI Tutor `/api/v1/tutoring` 下对应的固定路径。

| 方法 | 路径 | 行为 |
|---|---|---|
| POST | `/chat` | 首轮发本轮消息；续聊追加 `conversationId`，由 AI Tutor 读取历史 |
| GET | `/conversations` | 获取该学生的会话；包含可查询的未完成首轮 |
| DELETE | `/conversations` | Soft-delete all conversations for the verified student; return `{ "deletedCount": n }` |
| DELETE | `/conversations/{id}` | Hide one conversation for the verified student and return its `{ "id": "…" }`. An active turn in this conversation returns 409. A hidden, missing or foreign conversation returns 404. The same retention rules apply as for clearing history. |
| GET | `/conversations/{id}` | 读取完成消息、原图和最近一次启动的执行状态 |
| GET | `/executions/{id}` | 查询所属执行状态和未完成输入/部分回答 |
| POST | `/executions/{id}/stop` | 停止指定执行；已经完成时返回真实完成状态 |
| POST | `/executions/{id}/resume` | 显式恢复原输入；BFF 只追加当前可信背景，不接受浏览器替换恢复输入 |
| GET | `/memories` | 读取该学生的有效辅导记忆，最多 50 条 |
| PUT | `/memories/{id}` | 更正内容、事实/推断性质，提交当前 `version` |
| DELETE | `/memories/{id}` | 确认删除，JSON 请求体提交当前 `version` |

会话和执行 ID 使用 UUID。AI Tutor 的旧历史响应保持不变；BFF 在列表固定请求 `includeIncomplete=true`，详情固定请求 `execution=true`。执行状态为 `running`、`completed`、`interrupted`、`cancelled` 或 `failed`。完成执行的输入和答案已在历史中，不重复嵌入状态详情；未完成执行单独保留其输入和部分回答。

History clearing forwards no browser body, cookies or ownership headers. The BFF rechecks the student association and sends a fixed provider `DELETE /api/v1/tutoring/conversations` with its verified owner. A successful JSON response must contain a nonnegative integer `deletedCount`; only that field is returned. `409 CONVERSATION_BUSY` means nothing was cleared because an answer is still active. The provider atomically marks all nondeleted owner conversations, including unfinished shells, with `deleted_at`; messages, images, executions, checkpoints and memory records remain stored. Deleted conversations and their executions cannot be read, continued or resumed, and automatic memories sourced from them become invalid, including late extraction results. User-corrected memories remain available. Deploy the compatible provider before the BFF and UI; rollback to a provider without deletion filtering would expose hidden history. This adds no Portal database, physical cleanup, retention policy, restore operation or cross-system student deletion.

AI Tutor 使用新增的 `agent_executions` 表持久化原请求、会话版本和状态；启动/恢复次序独立于状态更新时间，停止旧执行不会把旧问题变成当前问题。完成历史与执行完成状态在同一事务提交。历史版本已推进时不能恢复旧执行；已完成执行可复用结果而不再次调用模型。恢复入口沿用模型调用限流。

当前执行注册与恢复按单 Node 写入进程设计，两个 HTTP 监听器共享仓库。重启会把上一进程遗留的运行记录标为中断；不能把多个独立进程直接接到同一执行库来实现多实例运行。

### SSE 与完成确认

学生归属模式只接受 UTF-8 `text/event-stream`。`X-Conversation-Id` 和 `X-Execution-Id` 响应头在 BFF 验证 UUID 后转发；已受理但在首段输出前失败时，有效 ID 仍供显式恢复使用。成功流缺失有效 ID 或返回旧文本 / NDJSON 时，BFF 明确失败。

SSE 使用 `event: reasoning|text|done|error`，`data` 为 JSON。文字事件为 `{text}`，`done` 为 `{conversationId,executionId,memoryStatus?}`，错误为安全的 `{code,message}`。前端支持跨分块 UTF-8、CR/LF/CRLF、多行 data 与注释，并核对完成 ID；EOF 不替代 `done`，未知事件不作为答案显示。思路摘要不写入完成历史。

页面提供历史列表、打开会话、更新执行状态和显式恢复。读取历史不会启动模型。运行中执行不能通过 Enter 绕过发送限制。停止先取消本地流，再对已知执行请求停止；若服务端已完成，则重新读取已保存历史，保留新草稿和图片，不将完成回合误标为丢弃。首段响应前尚无执行 ID 时，只能先取消本地请求，再从历史核对受理状态。

### 文字辅导记忆

只对带可信归属的 SSE 生成启用自动记忆。答案与历史提交成功后，从准确的完成回合读取问题和回答文字，不附加图片、思路摘要、登录凭据、学生背景或归属标识。用户已授权将这些文字及已有辅导记忆发送给现有模型服务商；文字本身可能包含个人信息。旧无状态、文本与 NDJSON 调用不触发自动记忆；已完成执行的结果重放不重新提炼。

模型决定是否提炼、添加、修订或失效记忆，以及下一次答疑需要哪些记忆。后端只接受结构合法且引用学生问题原文的操作；教师答案本身、提问和年级均不能证明掌握程度。记忆区分 `fact`（学生自述）和 `inference`（可修订判断），保存 `id/content/kind/provenance/sourceConversationId/sourcePosition/sourceQuote/version/updatedAt`。当前来源只使用本服务完成对话，没有接入成绩或作业记录。

每学生最多 50 条有效记忆，每条内容最多 400 个 Unicode 字符、来源原文最多 200 个；每次提炼最多 3 个操作，每次答疑最多选 5 条相关记忆。完成回合文字 JSON 独立上限 64 KiB，超限明确跳过提炼，不截断历史；加入候选后的分析 JSON 上限 256 KiB，覆盖合法的满容量 Unicode 候选。选择/提炼超时分别为 15/20 秒，输出最多 2,048 tokens，不做服务层自动重试，供应商切换、日配额和日志元数据复用现有模型路由，操作标记为 `memory`。有候选记忆时一轮会多一次选择调用，完成后还可多一次提炼调用，实际供应商兜底可能增加调用次数。

新增 `agent_memories` 和 `agent_memory_sources` 表分别管理记忆与已处理回合标记，`agent_memory_revisions` 记录每学生单调递增的人工维护版本，与成功更正/删除原子更新。自动记忆的原文来源失效时不再加载；更正使用预期版本并标记 `user-correction`，自动提炼不能覆盖。答疑开始时固定记忆快照及人工维护版本，提炼发起前及写入前均复核，选择结束后也复核条目版本；回答生成或记忆处理期间的人工更正/删除优先，即使活跃列表先新增后删除又恢复空集合，迟到结果也不能恢复旧内容。删除清空记忆内容及原文引用，保留墓碑和已处理回合标记，防止同一旧回合重新生成；不删除原始历史，也不禁止未来新对话提供新证据。

BFF 的记忆请求上限 16 KiB、响应上限 512 KiB，只转发允许字段和重新解析的学生归属。跨学生记录返回 404，过期版本返回 409。页面的独立记忆面板支持来源核对、更正和确认删除，并对迟到响应做学生/账号隔离。读取、编辑和删除本身不调用模型。

`memoryStatus` 为 `updated/unchanged/skipped/unavailable`。选择失败时仍可用当前对话回答；提炼失败不撤销已保存的回答和完成状态，页面提示本次记忆不可用。断流后先查询历史/执行状态；完成历史可能已经提交但 `done` 尚未送达。当前没有独立的旧回合重提炼入口，不自动后台重试。生命周期、自动保留期限与跨系统删除规则未扩展。

### 预算、兼容与验证

Chat accepts 128 MiB per upload, with up to nine images per turn and 10 MiB per original. Owned follow-ups send only the new turn. AI Tutor enforces its separate retained-image budget and prepares model inputs, including historical photos. Each saved answer retains the 8 MiB limit. The BFF reads up to 272 MiB for combined conversation and execution detail. Enable support for 10 MiB shared originals in Studia and the matching ai-tutor provider before switching the portal.

现代页面与新 AI Tutor 必须作为兼容组合部署，地址使用可信私有后端或来源受限入口；旧客户端仍可按原格式调用。

### Mistake tools

Student-scoped chat and explicit resume provide operation-bound capabilities for AI Tutor to query confirmed mistakes, read existing analysis and inspect source images. Every callback rechecks current student association. Typed source references open an authorized, read-only mistake drawer. Configuration, authorization lifecycle, pagination, budgets, failure semantics and verification are maintained in [Mistake reading and tutoring](../modules/AiTutor/LearningTools.md). AI Tutor must configure `RUOYU_LEARNING_URL` for these tools; ordinary chat remains available without it.

当前回归入口：

```sh
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --configuration Release
node --test tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-rendering.test.cjs tests/frontend/ai-tutor-memories.test.cjs
python3 tests/documentation/check_docs.py
```

在 `src/user_portal/frontend/` 运行 `npm run build`；AI Tutor 仓库运行 `npm test`、`npm run typecheck`、`npm run format:check`、`npm run build` 和 `npm run verify:public-api`。模拟供应商验证不证明真实模型质量、实际部署或 GUI 已验收。

### 本地实施验证记录（2026-11-02）

| 验证范围 | 结果 |
|---|---|
| User Portal Release 构建与后端测试 | 构建 0 警告 / 0 错误；882 / 882 测试通过 |
| 答疑、渲染及记忆前端测试 | 79 / 79 通过；`vue-tsc` 与 Vite 构建通过 |
| AI Tutor 服务测试 | 188 / 188 通过，包含 12 项记忆专项 |
| AI Tutor 类型、格式与构建 | 全部通过 |
| 打包服务公共接口模拟联调 | 通过；包含两监听器、流式输出、取消、配额持久化、历史/原图重启读取及归属隔离 |
| 文档校验 | 666 个 Markdown 文件通过，0 个基线失效链接 |
| 独立代码复审 | 已修复满容量分析预算、主回答期间人工维护、双会话新增后删除导致空快照回退三类问题；无剩余可操作高/中风险发现 |

专项覆盖完成文字提炼、图片/背景/归属不进入额外模型请求、来源原文核对、未完成回合拒绝、模型异常/取消、Unicode 与容量边界、版本竞争、更正/删除优先及旧来源不重复提炼。前端覆盖版本化维护、安全展示、学生/账号切换后的迟到响应隔离及记忆失败仍保留已保存回答。

交付分支：Ruoyu 为 `zhf/dev`，AI Tutor 为 `main`；设计文档起始提交为 `c6bd8246`，本次实施与同步文档的最终提交以两仓库 Git 记录为准。上述验证是本地源码与模拟服务验证；未部署、未做真实模型质量或 GUI 验收，未执行生产迁移、旧历史迁移或跨系统学生删除。沿用已有依赖版本；前阶段审计发现的 5 项 high 依赖告警未在本次范围内升级。

## Conversation question integration

The BFF proxies owned question metadata and question-level assets that AI Tutor keeps in its conversation history (`conversations/{id}/questions`, `conversations/{id}/assets/{assetId}`). History and response metadata are projected from the trusted provider; browser chat bodies cannot supply authoritative annotations or owners. Conversation collection into Emenda, its collection key, authorization callback, operation status and history-clear stop barrier were retired with Emenda `mistake-http-v11`; see [Conversation collection (retired)](../modules/AiTutor/LearningTools.md#conversation-collection-retired).

### Rejoining an admitted answer

A student-scoped chat accepts a random UUID v4 in `X-Client-Execution-Id`. After a complete upload, the BFF keeps this opted-in provider operation and its bounded learning capability alive when the viewer leaves. Explicit stop targets that ID. A viewer reconnecting after loss of the original stream uses authorized `GET executions/{id}/events` through the same BFF prefix. The BFF verifies the execution header and relays the SSE stream without buffering. The initial `snapshot {text, reasoning}` replaces the partial answer and thinking summary. Subsequent `reasoning {text}` and `text {text}` append to their respective fields. An older Agent may omit the summary. Status events report retries and a terminal event prompts a fresh history read. The Agent holds the summary in memory for the active execution and its attached viewers. An exhausted model overload returns `503 UPSTREAM_BUSY`; the original execution supports explicit resume. Roll out the matching Agent, BFF, then frontend.
