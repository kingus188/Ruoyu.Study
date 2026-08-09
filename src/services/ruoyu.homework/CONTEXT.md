# Homework

Homework 定义教师布置的学习任务，以及学生提交和教师评审这些任务的生命周期。

## Language

**Homework**:
由 Teacher 布置给一个或多个 Student 的学习任务。
_Avoid_: Submission、Mistake Item

**Submission**:
Student 为完成 Homework 提交的学习成果或证明。
_Avoid_: Homework、Upload Record

**Review**:
Teacher 对 Submission 给出的评分和评语。
_Avoid_: Mistake Review、Storage Resolution

**Annotation Mark**:
Teacher 在 Submission 原图上创建的一次可独立选择的勾画、笔迹或文字标记。
_Avoid_: Rendered Review Image、Review Comment

**Annotation Revision**:
一张 Submission 原图在某次保存后的完整批注状态；历史 Revision 只追加、不覆盖。
_Avoid_: Student Submission、Image Upload Record

Annotation Revision 的 `document_json` 是批注权威数据。前端显示时将其叠加到 Submission 原图；合成图片若存在，只能作为可重建的派生缓存。

**Periodic Check-In**:
要求 Student 在一个时间窗口内重复提交的 Homework 类型。
_Avoid_: Independent Check-In Task、Habit Context

**Daily Submission**:
Periodic Check-In 中某个 Student 在某一学习日的 Submission。
_Avoid_: Homework Detail、Upload Record
