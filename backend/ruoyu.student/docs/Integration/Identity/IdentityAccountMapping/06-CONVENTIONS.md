# IdentityAccountMapping — 约定

## 命名约定

- 功能块名：`Identity`
- 功能点名：`IdentityAccountMapping`
- 方向标注为"逻辑依赖"，因为 student 不主动调用 Identity API

## 交互约定

- student 只持有 `identity_account_id` 引用
- 不持有用户名、密码、认证状态
- 账户真实性由上游保证
- 映射关系归 student 主责

## 日志约定

- 记录 account_id 和 student_id
- 不记录 Identity 的密码和认证信息
- 可通过 account_id 串联 portal 和 student 日志
