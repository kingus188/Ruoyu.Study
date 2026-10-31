# Notebook — 学生生词本

> 决策与业务规则见 [ADR-0027](../../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；术语见
> [Vocabulary Learning CONTEXT](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)（Vocabulary Notebook、Notebook Item、
> Meaning Submission、Supplementary Book）。本文只记录 Student 的接口、数据与集成契约。

## HTTP 接口

受信任内部调用（ADR-0002/ADR-0019）：studentId 与 actor 由 Portal 在请求边界校验后注入。

| 方法与路由 | 说明 |
|---|---|
| `GET /api/vocabulary/notebook/search?keyword=` | 转发 Lexarbor `GET /integration/vocabulary/search`；`keyword` 1–100 字符。返回 `items`：`wordId, word, wordKey, phoneticUk, phoneticUs, bookId, bookName, meaningId, partOfSpeech, meaning, meaningKey` |
| `GET /api/vocabulary/students/{studentId}/notebook` | 先尽力同步审核结果，再返回全部条目（最近加入在前）：`id, wordKey, meaningKey, word, partOfSpeech, meaning, status(ready/pending), addedBy(student/teacher), addedByTeacherId, addedAt, learned` |
| `POST /api/vocabulary/students/{studentId}/notebook/items` | `{actor, word, meaningId}` 引用已有释义（`word` 为搜索用拼写，服务端用它重新搜索并核对 `meaningId`）；`{actor, word, partOfSpeech?, meaning}` 提交投稿。返回条目 |
| `POST /api/vocabulary/students/{studentId}/notebook/items/{itemId}/remove` | `{actor}`；学生不能移除教师加入的条目 |

`actor` 为 `{"type":"student"}` 或 `{"type":"teacher","teacherId":"…"}`。错误：400 `VOCAB_NOTEBOOK_INVALID`（空或超长：单词 100、释义 500、词性 32）/ `VOCAB_NOTEBOOK_ACTOR_INVALID`；403 `VOCAB_NOTEBOOK_REMOVE_FORBIDDEN`；404 `VOCAB_STUDENT_NOT_FOUND` / `VOCAB_NOTEBOOK_ITEM_NOT_FOUND` / `VOCAB_NOTEBOOK_MEANING_NOT_FOUND`（引用的释义已不在启用词书中）；503 `VOCAB_CATALOG_UNAVAILABLE`（Lexarbor 不可用或未启用集成，状态不变）。

## 条目与合并

条目按 `(student_id, word_key, meaning_key)` 唯一，与记忆卡同键：引用已有释义时键取 Lexarbor 的 `wordKey`/`meaningKey`，投稿取投稿返回的同名键。同键再次加入不新增条目：已审核定位覆盖待审投稿；教师加入覆盖学生加入（之后学生不能移除）；保留最早加入时间。移除只删条目，不动记忆卡、复习和 Lexarbor 内容。

## 审核结果同步

读取生词本和安排当日新词时，Student 对待审条目批量调用 Lexarbor `POST /integration/meaning-submissions/lookup`（每批 100 个）：

| 投稿结果 | 条目 |
|---|---|
| 仍待审 / 查不到 | 不变 |
| 通过且未改字（`definitionKept`） | 改为 Ready，指向补充词书里的释义，键不变，学习无缝延续 |
| 通过但改了单词或释义 | 改指新键并合并到同键条目；旧卡保留为历史，不再出题 |
| 驳回 | 静默删除条目；已学的卡保留 |

查询失败只记录告警并沿用现有快照，不影响读取和背单词。

## 新词来源与出题

[DailyLearning](./DailyLearning.md) 的今日学习组与继续学习批次先取生词本中尚无记忆卡的词义（按加入先后），再取 Plan Scope；计划总词数与学习进度只按 Plan Scope 计算。

待审条目以 `bookId = "lexarbor-submission"`、`wordId = meaningId = 投稿 ID` 进入当日名单与已发题目快照。出题端口据此改调 Lexarbor `POST /integration/meaning-submissions/{id}/question`（干扰项取自全部启用词书）；投稿驳回或通过时改了字返回 404，按「跳过」处理。这类题目没有发音（`VOCAB_AUDIO_UNAVAILABLE`），不调用 Lexarbor。补充词书本身出题时由 Lexarbor 从其他启用词书补足干扰项。

## Lexarbor 集成身份

集成接口需要服务令牌（ADR-0027，沿用 [ADR-0014](../../../../../../docs/adr/0014-mistake-student-local-service-identity.md) 的模式）：`LexarborServiceTokenHandler` 用部署私钥逐请求签发 RS256 JWT（`kid`、`iss`、`aud`、`sub`、`scope=meaning-submissions`、`iat`、寿命 60 秒、随机 `jti`），只挂在命名客户端 `LexarborIntegration` 上，超时 5 秒。公共只读调用（范围、出题、发音）仍匿名。配置见 [Deployment](../../development/Deployment.md#学生生词本lexarbor-集成)。

补充词书由 `Lexarbor:SupplementaryBookId` 指定：它不出现在计划可选书单中，作为计划范围时按「书不存在」拒绝。

## 数据

表 [`vocab_notebook_item`](../../database/tables/vocab_notebook_item.md)（迁移 `20261101000000_AddVocabularyNotebook`，`DatabaseInitializer` 双轨幂等建表）。

## 验证

- `VocabularyNotebookServiceTests`：引用、合并与教师接管、删除权限、审核结果三种同步、查询失败、校验，以及生词先于 Plan Scope 出新词、待审词走投稿出题。
- `VocabularyNotebookPostgresTests`：真实 PostgreSQL 上的 CHECK、唯一键与学生级联删除；`MigrationDiscoveryPostgresTests` 覆盖迁移链，模型快照由 `TextbookListeningPostgresTests` 校验。
