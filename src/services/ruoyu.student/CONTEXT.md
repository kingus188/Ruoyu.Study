# Learner

Learner 定义学生身份、学习范围和学生侧学习图片采集。它不拥有认证账户、错题或作业生命周期。

## Language

**Student**:
参与学习活动并拥有学习档案的主体。
_Avoid_: Account、User

**Account Mapping**:
Account 与 Student 之间的授权关联，使一个认证账户能够进入学生上下文。
_Avoid_: Credential、Staff Membership

**Open Subject**:
Student 当前可参与学习活动的 Subject。
_Avoid_: Subject Assignment、Question Tag

**Upload Record**:
Student 提交的一批学习图片及其采集生命周期，是向其他学习上下文分发内容的来源。
_Avoid_: Mistake Item、Homework、Document File

**Image Fingerprint**:
学习图片的内容身份，用于识别同一图片在采集生命周期中的重复出现。
_Avoid_: Image Path、Upload Record

**Upload Content Revision**:
Student 发布的一版有序图片描述的来源身份；学生归属、图片路径、类型、顺序或旋转变化产生新身份，普通元数据变化保持身份。它不保留历史，也不冻结来源内容。
_Avoid_: Version、Image Fingerprint、Processing Cursor、Snapshot

**Acquired Source Snapshot**:
被显式取得的一份完整来源描述，其学生归属、图片描述与源图在 Learner 内保持不可变及受保护引用。它不代表 Mistake 的业务领取、目标复制、完成确认或可释放证明。
_Avoid_: Processing、Content Revision、Lease、Acknowledgement
