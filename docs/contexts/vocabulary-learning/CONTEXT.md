# Vocabulary Learning

Vocabulary Learning 定义学生的词汇学习计划、记忆状态与复习调度。它不拥有词库内容（由外部产品 Lexarbor 提供），也不拥有打卡作业的布置与提交（Homework）。

## Language

**Vocabulary Learning Plan**:
学生自建或教师指派的持续词汇学习计划，两者是同一种计划；每个 Student 同一时间至多有一个进行中。新词学完后计划不结束，每天继续安排范围内的到期复习，只有被结束才终止；漏打卡则顺延。
_Avoid_: Homework、Periodic Check-In

**Plan Scope**:
计划要学的内容：按顺序排列的一本或多本书，每本书可以限定单元。Scope Expansion 只指追加书、追加单元或把部分单元改为整本书；删除、换书和调整顺序都不是扩大。
_Avoid_: Book、Range

**Plan Controller**:
当前拥有 Vocabulary Learning Plan 控制权的主体：学生自建且未被教师调整的计划为 Student；教师新建、调整过或接管过的计划为 Teacher。学生对 Student 控制的计划可改全部参数并可结束；对 Teacher 控制的计划只能扩大范围或调高每日新词数量，不能结束。
_Avoid_: Teacher、Staff Membership

**Memory Card**:
一个 Student 对一个词义的长期记忆状态，按 FSRS 调度复习；跨书时同一单词、同一释义视为同一张卡。
_Avoid_: Mistake Item、Practice

**Memory Stage**:
按记忆强度展示的记忆阶段：新词、学习中、熟悉、掌握。Vocabulary Size 只统计"掌握"。
_Avoid_: Grade、Review

**Due Review**:
今天到期需要复习的 Memory Card，包括以前计划遗留的到期卡；进行中计划每天按两组上限从当前范围挑选，只有入选者计入当日要求；无进行中计划时仍可独立复习。
_Avoid_: Daily Submission、Practice

**Free Review**:
没有进行中计划时，对既有到期 Memory Card 的独立复习；题目直接属于 Student，不生成计划日、不增加任何计划进度或打卡。
_Avoid_: New Learning、Plan Day、Session

**Plan Day / Check-in Day**:
Vocabulary Learning Plan 在 Student 本地日历上的一日学习单位，保存两组固定名单：今日学习优先新词、不足用到期词补位，今日复习独立安排到期词；两组各以每日计划数量为上限，旧词互不重复且优先保证独立复习组。有实际任务且两组均完成才算打卡，无任务日不自动打卡。
_Avoid_: Daily Submission、Periodic Check-In

**Extra Learning Batch**:
当天打卡后的有限新词学习批次，大小取开始时的每日计划数量，不足时取实际剩余词数；完成后可显式再开一批。保存独立进度并可恢复，推进真实学习进度而不增加新的打卡。
_Avoid_: Plan Day、Free Review

**Cumulative Check-in Days**:
Student 在所有计划（进行中、已结束、历史已完成）中打卡的不同本地日期数；换计划不清零，同一天多个计划只算一天。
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
