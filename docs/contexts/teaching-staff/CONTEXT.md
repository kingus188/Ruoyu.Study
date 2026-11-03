# Teaching Staff

Teaching Staff defines the business identity of staff members and their subject assignments. The authentication account itself is defined by Identity and Access.

## Language

**Staff Membership**:
The fact that an Account holds a Teacher or Assistant business identity on the platform.
An existing dual Teacher and Assistant identity forms two separately valid authorizations; neither becomes invalid because the other exists.
_Avoid_: Account, Credential, Role Claim

**Teacher**:
A Staff Membership that can assign and review learning tasks.
_Avoid_: Account, Reviewer

**Assistant**:
A Staff Membership that helps process learning content and review work.
_Avoid_: Teacher, Account

**Subject Assignment**:
The set of Subjects a Staff Membership is authorized to participate in.
_Avoid_: Open Subject, Question Tag
