# Vocabulary Learning

Vocabulary Learning 定义学生的词汇学习计划、记忆状态与复习调度。它不拥有词库内容（由外部产品 Lexarbor 提供），也不拥有打卡作业的布置与提交（Homework）。

## Language

**Vocabulary Learning Plan**:
学生自建或教师指派的词汇学习计划，两者是同一种计划；每个 Student 同一时间至多有一个进行中。计划在范围内新词全部学完时结束，漏打卡则顺延。
_Avoid_: Homework、Periodic Check-In

**Plan Controller**:
当前拥有 Vocabulary Learning Plan 控制权的主体：学生自建的计划为 Student；只有教师新建的计划（以及历史上被接管过的计划）为 Teacher。控制权决定谁可以结束计划，以及学生能改什么：学生对自建计划可改全部参数，对教师控制的计划只能调高每日新词数量。教师可以调整任意进行中计划的参数，但调整不改变控制权。
_Avoid_: Teacher、Staff Membership

**Memory Card**:
一个 Student 对一个词义的长期记忆状态，按 FSRS 调度复习；跨书时同一单词、同一释义视为同一张卡。
_Avoid_: Mistake Item、Practice

**Memory Stage**:
按记忆强度展示的记忆阶段：新词、学习中、熟悉、掌握。Vocabulary Size 只统计"掌握"。
_Avoid_: Grade、Review

**Due Review**:
今天到期需要复习的 Memory Card，包括以前计划遗留的到期卡；其中只有当前计划范围内的部分计入当天完成要求；无进行中计划时仍可独立复习。
_Avoid_: Daily Submission、Practice

**Free Review**:
没有进行中计划时，对既有到期 Memory Card 的独立复习；题目直接属于 Student，不生成计划日、不增加任何计划进度或打卡。
_Avoid_: New Learning、Plan Day、Session

**Plan Day / Check-in Day**:
Vocabulary Learning Plan 在 Student 本地日历上的一日学习单位，记录当日新词完成与范围内到期复习完成情况；完成当日要求即视为当天打卡。
_Avoid_: Daily Submission、Periodic Check-In

**Learning Progress**:
已学新词数 ÷ 计划总词数，按单词计数，衡量计划推进程度。
_Avoid_: Check-in Rate、Vocabulary Size

**Check-in Rate**:
打卡天数 ÷ 从计划开始到今天（或结束日）经过的天数，衡量坚持程度。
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
