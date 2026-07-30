# Teaching Staff

Teaching Staff 定义教职人员的业务身份及其学科分配。认证账户本身由 Identity and Access 定义。

## Language

**Staff Membership**:
Account 在平台中拥有 Teacher 或 Assistant 业务身份的事实。
_Avoid_: Account、Credential、Role Claim

**Teacher**:
可以布置和评审学习任务的 Staff Membership。
_Avoid_: Account、Reviewer

**Assistant**:
协助处理学习内容和审核工作的 Staff Membership，与 Teacher 身份互斥。
_Avoid_: Teacher、Account

**Subject Assignment**:
Staff Membership 被授权参与的 Subject 集合。
_Avoid_: Open Subject、Question Tag
