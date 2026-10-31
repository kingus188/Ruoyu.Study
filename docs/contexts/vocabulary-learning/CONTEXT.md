# Vocabulary Learning

Vocabulary Learning 定义学生持续的日常背单词、记忆状态与复习调度。日常打卡属于本上下文；词库内容由外部产品 Lexarbor 提供。

## Language

**Vocabulary Learning Plan**:
学生自建或教师设置的持续日常背单词；每个 Student 同一时间至多有一份当前设置，且必须有新词范围。没有设置时不能打卡，只能复习到期词；只完成当天任务，长期任务不结束。
_Avoid_: Homework、Periodic Check-In

**Plan Scope**:
新词来源：按顺序排列的一到多本词书，每本书可以限定单元。范围内新词学完后两组都从已学词安排，直到追加词书或单元。Scope Expansion 指追加书、追加单元或把部分单元改为整本书；删除、换书和调整顺序都不是扩大。
_Avoid_: Book、Range

**Vocabulary Notebook**:
每个 Student 一本的生词本，由学生本人或其英语教师手动加入词义；其中尚无 Memory Card 的词义优先作为新词学习。它不是 Plan Scope 的一段，不计入计划总词数与 Learning Progress。
_Avoid_: Plan Scope、Error-prone Meaning、自定义词书

**Notebook Item**:
Vocabulary Notebook 中的一个词义，与 Memory Card 同样按单词和释义识别，并记录由学生还是教师加入。学生只能移除自己加入的条目，教师可以移除任何条目；移除不影响记忆卡与复习。
_Avoid_: Memory Card、Vocabulary Entry

**Meaning Submission**:
Lexarbor 全库都没有的词义，由加词的学生或教师填写词性与中文释义后提交 Lexarbor 管理员审核。审核前只有该生词本的学生能学；通过后进入 Supplementary Book，被驳回则静默移出生词本。
_Avoid_: 自定义词书、Mistake Item

**Supplementary Book**:
Lexarbor 中唯一一本收纳审核通过的 Meaning Submission 的词书；可被搜索引用和出题，但不能作为 Plan Scope。
_Avoid_: Vocabulary Notebook、自定义词书

**Plan Controller**:
当前拥有 Vocabulary Learning Plan 控制权的主体：学生自建且未被教师调整的为 Student；教师新建、调整过或接管过的为 Teacher。学生对 Student 控制的设置可改全部参数；对 Teacher 控制的设置只能扩大新词范围或调高每组词数。
_Avoid_: Teacher、Staff Membership

**Memory Card**:
一个 Student 对一个词义的长期记忆状态，按 FSRS 调度复习；跨书时同一单词、同一释义视为同一张卡。
_Avoid_: Mistake Item、Practice

**Memory Stage**:
按记忆强度展示的记忆阶段：新词、学习中、熟悉、掌握。Vocabulary Size 只统计"掌握"。
_Avoid_: Grade、Review

**Due Review**:
今天到期需要复习的 Memory Card，包括历史范围遗留的卡。日常任务从全部已学词选词，到期词优先，不足时用未到期词补足；只有当天入选者计入要求。
_Avoid_: Daily Submission、Practice

**Free Review**:
没有进行中计划时，对既有到期 Memory Card 的独立复习；题目直接属于 Student，不生成计划日、不增加任何计划进度或打卡。
_Avoid_: New Learning、Plan Day、Session

**Plan Day / Check-in Day**:
Vocabulary Learning Plan 在服务端北京时间日历上的一日学习单位，保存两组固定名单：今日学习优先新词（先 Vocabulary Notebook、后 Plan Scope）、不足用已学词补位，今日复习独立安排已学词；两组各以每组词数为上限，到期优先，旧词互不重复且优先保证独立复习组。有实际任务且两组均完成才算打卡，无任务日不自动打卡。
_Avoid_: Daily Submission、Periodic Check-In

**Extra Learning Batch**:
当天打卡后的有限新词学习批次，新词来源顺序与 Plan Day 相同，大小取开始时的每日计划数量，不足时取实际剩余词数；完成后可显式再开一批。保存独立进度并可恢复，推进真实学习进度而不增加新的打卡。
_Avoid_: Plan Day、Free Review

**Cumulative Check-in Days**:
Student 在所有计划（进行中、已结束、历史已完成）中打卡的不同北京时间日期数；换计划不清零，同一天多个计划只算一天。
_Avoid_: Check-in Rate、Vocabulary Size

**Check-in Streak**:
从今天（已打卡时）或昨天往回连续打卡的天数；遇到计划覆盖却未打卡的一天就中断，没有计划的日子与今天尚未完成都不中断。
_Avoid_: Cumulative Check-in Days、Check-in Rate

**Learning Progress**:
已学新词数 ÷ 计划总词数，按单词计数，衡量计划推进程度；达到 100% 只表示当前范围的新词已学完，计划仍在进行。
_Avoid_: Check-in Rate、Vocabulary Size

**Check-in Rate**:
打卡天数 ÷ 从计划开始到今天（或结束日）经过的天数，衡量坚持程度；历史上已完成后又恢复的计划不计入中间的空档天数。
_Avoid_: Learning Progress、Completion Rate

**Question Type**:
一道题考查词义的方式：英译中、中译英（两者为选择题）与填字母（拼写回忆）。新词首题固定为英译中，复习在题型间随机。
_Avoid_: Question Kind、Mode

**Fill-in-Letters Question**:
给出中文释义和隐藏部分字母的单词，由学生填入隐藏字母的题型；考查拼写回忆，而非从选项中识别。
_Avoid_: Spelling Test、Dictation

**Error-prone Meaning**:
按近期作答表现（如近 30 天错误率高或遗忘次数多）判定为易错的词义，精确到词义与题型，稳定掌握后自动移出。
_Avoid_: Mistake Item、Practice

**Vocabulary Size**:
系统内 Memory Stage 为"掌握"的词数（一个单词或短语各计一个），不是真实词汇量的估算。
_Avoid_: Learning Progress、真实词汇量估算
