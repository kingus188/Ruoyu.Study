# Teaching Staff

Teaching Staff defines the business identity of staff members and their subject assignments. The authentication account itself is defined by Identity and Access.

## Language

**Staff Membership**:
The fact that an Account holds a Teacher business identity on the platform.
_Avoid_: Account, Credential, Role Claim

**Teacher**:
A Staff Membership that can assign and review learning tasks.
_Avoid_: Account, Reviewer

**Subject Assignment**:
The set of Subjects a Staff Membership is authorized to participate in.
_Avoid_: Open Subject, Question Tag

Staff membership normally routes an account to the Teacher Portal. A separate, administrator-managed student portal grant allows a teacher to act as a learner for the profiles linked to that account. Managing students alone does not enable the grant. Teacher-mode homework and mistake review require their existing subject assignments.

For [scoped questions](../../adr/0047-scoped-agent-questions.md), every history, message, attachment and stream operation requires a current staff member, a managed learner and an assigned subject. The portal role does not establish that relationship.
