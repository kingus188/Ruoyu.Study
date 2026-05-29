# 数据库设计规范

## 目录
- [数据库清单](#数据库清单)
- [数据库结构](#数据库结构)
  - [Identity 数据库](#identity-数据库)
  - [Student 数据库](#student-数据库)
  - [Question Bank 数据库](#question-bank-数据库)
  - [Mistake 数据库](#mistake-数据库)
  - [Homework 数据库](#homework-数据库)
  - [Vocabulary 数据库](#vocabulary-数据库)
- [实体关系图](#实体关系图)
- [索引设计](#索引设计)

---

## 数据库清单

| 数据库名称 | 用途 | 数据库类型 | 服务名称 |
|-----------|------|-----------|---------|
| `ruoyu_identity` | 用户身份认证 | PostgreSQL/SQLite | QuantumZhou.Identity |
| `ruoyu_student` | 学生档案与学习记录 | PostgreSQL | ruoyu.student |
| `ruoyu_questionbank` | 题库与知识点 | PostgreSQL | ruoyu.questionBank |
| `ruoyu_mistake` | 错题本 | PostgreSQL | ruoyu.mistake |
| `ruoyu_homework` | 作业管理 | PostgreSQL | ruoyu.homework |
| `ruoyu_vocabulary` | 词汇本 | PostgreSQL | ruoyu.vocabulary |

---

## 数据库结构

### Identity 数据库

#### accounts 表
用户账户主表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 账户ID |
| is_active | BOOLEAN | NOT NULL DEFAULT true | 账户是否活跃 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| remark | VARCHAR(500) | - | 管理员备注 |
| nickname | VARCHAR(100) | - | 用户昵称 |
| last_login_at | TIMESTAMPTZ | - | 最后登录时间 |
| last_login_ip | VARCHAR(45) | - | 最后登录IP |
| last_login_method | VARCHAR(50) | - | 最后登录方式 |
| total_login_count | INTEGER | NOT NULL DEFAULT 0 | 总登录次数 |

#### password_credentials 表
密码凭证表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 凭证ID |
| account_id | UUID | FK → accounts.id | 关联账户ID |
| username | VARCHAR(100) | UNIQUE NOT NULL | 用户名 |
| password_hash | VARCHAR(256) | NOT NULL | 密码哈希值 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

#### user_logins 表
第三方登录绑定表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 绑定ID |
| account_id | UUID | FK → accounts.id | 关联账户ID |
| provider_name | VARCHAR(100) | UNIQUE (provider_name, provider_user_id) | 提供商名称 |
| provider_user_id | VARCHAR(256) | - | 提供商用户ID |

#### refresh_tokens 表
刷新令牌表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 令牌ID |
| account_id | UUID | FK → accounts.id | 关联账户ID |
| token_value | VARCHAR(128) | UNIQUE NOT NULL | 令牌值 |
| expires_at | TIMESTAMPTZ | NOT NULL | 过期时间 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| is_revoked | BOOLEAN | NOT NULL DEFAULT false | 是否已撤销 |
| app_id | VARCHAR(100) | - | 应用ID |

#### app_registrations 表
应用注册表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 注册ID |
| app_id | VARCHAR(100) | UNIQUE NOT NULL | 应用ID |
| app_secret_hash | VARCHAR(256) | NOT NULL | 应用密钥哈希 |
| app_name | VARCHAR(200) | NOT NULL | 应用名称 |
| callback_url | VARCHAR(500) | - | 回调URL |
| is_active | BOOLEAN | NOT NULL DEFAULT true | 是否活跃 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| callback_expires_at | TIMESTAMPTZ | - | 回调过期时间 |

#### security_keys 表
安全密钥表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 密钥ID |
| key_id | VARCHAR(100) | UNIQUE NOT NULL | 密钥标识 |
| public_key_exponent | VARCHAR(4096) | - | RSA公钥指数 |
| public_key_modulus | VARCHAR(2048) | - | RSA公钥模数 |
| encrypted_private_key_params | VARCHAR(4096) | - | 加密的私钥参数 |
| encryption_salt | VARCHAR(256) | - | 加密盐值 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| expires_at | TIMESTAMPTZ | NOT NULL | 过期时间 |
| is_active | BOOLEAN | NOT NULL DEFAULT true | 是否活跃 |

#### otps 表
一次性密码表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | OTP ID |
| phone | VARCHAR(20) | NOT NULL | 手机号 |
| code | VARCHAR(10) | NOT NULL | 验证码 |
| expires_at | TIMESTAMPTZ | NOT NULL | 过期时间 |
| attempts | INTEGER | NOT NULL DEFAULT 0 | 尝试次数 |
| lockout_until | TIMESTAMPTZ | - | 锁定时间 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

#### login_attempts 表
登录尝试记录表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 记录ID |
| username | VARCHAR(100) | UNIQUE NOT NULL | 用户名 |
| last_attempt_at | TIMESTAMPTZ | NOT NULL | 最后尝试时间 |
| failed_attempts | INTEGER | NOT NULL DEFAULT 0 | 失败次数 |
| lockout_until | TIMESTAMPTZ | - | 锁定时间 |

#### login_histories 表
登录历史表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 历史ID |
| account_id | UUID | FK → accounts.id | 账户ID |
| username | VARCHAR(100) | NOT NULL | 用户名 |
| auth_method | VARCHAR(50) | NOT NULL | 认证方式 |
| event_type | VARCHAR(50) | NOT NULL | 事件类型 |
| client_ip | VARCHAR(45) | - | 客户端IP |
| user_agent | VARCHAR(500) | - | 用户代理 |
| failure_reason | VARCHAR(256) | - | 失败原因 |
| app_id | VARCHAR(100) | - | 应用ID |
| correlation_id | VARCHAR(64) | - | 关联ID |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

#### audit_logs 表
审计日志表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 日志ID |
| action | VARCHAR(100) | NOT NULL | 操作类型 |
| target_type | VARCHAR(100) | NOT NULL | 目标类型 |
| target_id | VARCHAR(64) | NOT NULL | 目标ID |
| actor_id | UUID | - | 操作者ID |
| actor_name | VARCHAR(100) | - | 操作者名称 |
| before_snapshot | TEXT | - | 操作前快照 |
| after_snapshot | TEXT | - | 操作后快照 |
| description | VARCHAR(500) | - | 描述 |
| client_ip | VARCHAR(45) | - | 客户端IP |
| correlation_id | VARCHAR(64) | - | 关联ID |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

---

### Student 数据库

#### student_profile 表
学生档案表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 学生ID |
| name | VARCHAR(100) | NOT NULL | 学生姓名 |
| grade | INTEGER | NOT NULL | 年级 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |

#### student_user_mapping 表
学生-用户映射表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| student_id | UUID | PK, FK → student_profile.id | 学生ID |
| user_id | VARCHAR(36) | PK | 用户ID |
| is_default | BOOLEAN | NOT NULL DEFAULT false | 是否默认 |

#### student_open_subjects 表
学生开放学科表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | ID |
| student_id | UUID | FK → student_profile.id | 学生ID |
| subject | INTEGER | NOT NULL | 学科 |
| open_start_date | DATE | NOT NULL | 开放开始日期 |
| open_end_date | DATE | - | 开放结束日期 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |

#### check_in 表
打卡记录表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 打卡ID |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| date | VARCHAR(10) | UNIQUE (student_id, date) | 打卡日期 (yyyy-MM-dd) |
| is_completed | BOOLEAN | NOT NULL | 是否已完成 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

#### check_in_item 表
打卡项目表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 项目ID |
| check_in_id | UUID | FK → check_in.id ON DELETE CASCADE | 打卡记录ID |
| type | INTEGER | NOT NULL | 项目类型 |
| is_completed | BOOLEAN | NOT NULL | 是否已完成 |
| completed_at | TIMESTAMPTZ | - | 完成时间 |

#### image_upload_record 表
图片上传记录表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 记录ID |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| status | INTEGER | NOT NULL | 状态 |
| classification | INTEGER | NOT NULL | 分类 |
| subject | INTEGER | NOT NULL | 学科 |
| grade | INTEGER | NOT NULL | 年级 |
| image_paths | TEXT | NOT NULL | 图片路径 (JSON) |
| comments | TEXT | - | 备注 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | - | 更新时间 |
| version | INTEGER | NOT NULL | 版本号 |
| image_rotations | TEXT | NOT NULL DEFAULT '[]' | 图片旋转角度 (JSON) |

#### image_fingerprint 表
图片指纹表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 指纹ID |
| hash | VARCHAR(64) | NOT NULL | 指纹哈希 |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| upload_record_id | UUID | FK → image_upload_record.id ON DELETE CASCADE | 上传记录ID |
| image_index | INTEGER | NOT NULL | 图片索引 |
| oss_path | TEXT | NOT NULL | OSS路径 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

---

### Question Bank 数据库

#### knowledge 表
知识点表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 知识点ID |
| parent_id | UUID | FK → knowledge.id | 父知识点ID |
| name | VARCHAR(255) | NOT NULL | 知识点名称 |
| description | TEXT | - | 描述 |
| created_by | VARCHAR(36) | - | 创建者ID |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| is_referenced | BOOLEAN | NOT NULL | 是否被引用 |
| subject | INTEGER | - | 学科 |
| grade | INTEGER | - | 年级 |
| updated_by | VARCHAR(36) | - | 更新者ID |
| updated_at | TIMESTAMPTZ | - | 更新时间 |

#### question 表
题目表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 题目ID |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |
| level | INTEGER | NOT NULL | 难度等级 |
| type | INTEGER | NOT NULL | 题目类型 |
| width | INTEGER | NOT NULL | 图片宽度 |
| height | INTEGER | NOT NULL | 图片高度 |
| picture_paths | TEXT | - | 图片路径 (JSON) |
| user_id | VARCHAR(36) | - | 用户ID |
| student_id | VARCHAR(36) | - | 学生ID |
| mistake_id | VARCHAR(36) | - | 错题ID |
| subject | INTEGER | NOT NULL | 学科 |
| grade | INTEGER | NOT NULL | 年级 |

#### question_content 表
题目内容表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| question_id | UUID | PK, FK → question.id | 题目ID |
| content | TEXT | - | 题目内容 |
| correct_answer | TEXT | - | 正确答案 |
| analysis | TEXT | - | 解析 |

#### question_knowledge 表
题目-知识点关联表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 关联ID |
| question_id | UUID | FK → question.id ON DELETE CASCADE | 题目ID |
| knowledge_id | UUID | FK → knowledge.id ON DELETE CASCADE | 知识点ID |
| weight | DOUBLE PRECISION | NOT NULL DEFAULT 1.0 | 权重 |

---

### Mistake 数据库

#### mistake_item 表
错题表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 错题ID |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| subject | INTEGER | NOT NULL | 学科 |
| grade | INTEGER | NOT NULL | 年级 |
| source_upload_id | VARCHAR(64) | NOT NULL | 源上传ID |
| source_regions | JSONB | NOT NULL | 源图片区域 (JSON) |
| review_status | INTEGER | NOT NULL | 审核状态 |
| reviewer_id | VARCHAR(36) | - | 审核者ID |
| reviewed_at | TIMESTAMPTZ | - | 审核时间 |
| review_comment | TEXT | - | 审核备注 |
| type | INTEGER | NOT NULL | 类型 |
| question_id | VARCHAR(36) | - | 题目ID |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | - | 更新时间 |

#### mistake_practice 表
错题练习表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 练习ID |
| mistake_item_id | UUID | FK → mistake_item.id ON DELETE CASCADE | 错题ID |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| practice_date | TIMESTAMPTZ | NOT NULL | 练习时间 |
| image_paths | JSONB | NOT NULL DEFAULT '[]' | 练习图片路径 |
| student_answer | TEXT | - | 学生答案 |
| is_correct | BOOLEAN | NOT NULL | 是否正确 |
| comments | TEXT | - | 备注 |

#### process_log 表
处理日志表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 日志ID |
| mistake_item_id | UUID | FK → mistake_item.id ON DELETE CASCADE | 错题ID |
| action | INTEGER | NOT NULL | 操作类型 |
| details | TEXT | - | 详情 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

---

### Homework 数据库

#### homework 表
作业表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 作业ID |
| student_id | VARCHAR(36) | NOT NULL | 学生ID |
| subject | INTEGER | NOT NULL | 学科 |
| grade | INTEGER | NOT NULL | 年级 |
| title | VARCHAR(200) | - | 标题 |
| status | INTEGER | NOT NULL | 状态 |
| deadline | TIMESTAMPTZ | - | 截止时间 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | - | 更新时间 |

#### homework_detail 表
作业详情表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 详情ID |
| homework_id | UUID | FK → homework.id ON DELETE CASCADE | 作业ID |
| image_paths | TEXT | NOT NULL DEFAULT '[]' | 图片路径 (JSON) |
| comments | TEXT | - | 备注 |

#### homework_process_log 表
作业处理日志表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | UUID | PK | 日志ID |
| homework_id | UUID | FK → homework.id ON DELETE CASCADE | 作业ID |
| action | INTEGER | NOT NULL | 操作类型 |
| details | TEXT | - | 详情 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |

---

### Vocabulary 数据库

#### vocabulary 表
词汇表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | VARCHAR(36) | PK | 词汇ID |
| word | VARCHAR(255) | UNIQUE NOT NULL | 单词 |
| phonetic | VARCHAR(255) | - | 音标 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |

#### vocabulary_book 表
词汇本表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | VARCHAR(36) | PK | 词汇本ID |
| book_name | VARCHAR(255) | NOT NULL | 词汇本名称 |
| description | TEXT | - | 描述 |
| publisher | VARCHAR(255) | - | 出版社 |
| education_level | VARCHAR(100) | - | 教育阶段 |
| grade | VARCHAR(100) | - | 年级 |
| category | VARCHAR(100) | - | 分类 |
| display_order | INTEGER | NOT NULL DEFAULT 0 | 显示顺序 |
| status | BOOLEAN | NOT NULL DEFAULT true | 状态 |
| icon_url | VARCHAR(500) | - | 图标URL |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |

#### vocabulary_meaning 表
词义表

| 字段名 | 类型 | 约束 | 说明 |
|-------|------|------|------|
| id | VARCHAR(36) | PK | 词义ID |
| vocabulary_id | VARCHAR(36) | FK → vocabulary.id ON DELETE CASCADE | 词汇ID |
| book_id | VARCHAR(36) | - | 词汇本ID |
| part_of_speech | VARCHAR(100) | - | 词性 |
| meaning | TEXT | NOT NULL | 词义 |
| example | TEXT | - | 例句 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间 |
| updated_at | TIMESTAMPTZ | NOT NULL | 更新时间 |

---

## 实体关系图

### Identity 数据库关系
```
accounts (1) ── (N) password_credentials
accounts (1) ── (N) user_logins
accounts (1) ── (N) refresh_tokens
accounts (1) ── (N) login_histories
accounts (1) ── (N) audit_logs (as actor)
```

### Student 数据库关系
```
student_profile (1) ── (N) student_user_mapping
student_profile (1) ── (N) check_in
student_profile (1) ── (N) student_open_subjects
check_in (1) ── (N) check_in_item
image_upload_record (1) ── (N) image_fingerprint
```

### Question Bank 数据库关系
```
knowledge (1) ── (N) knowledge (自关联，树形结构)
knowledge (1) ── (N) question_knowledge
question (1) ── (N) question_knowledge
question (1) ── (1) question_content
```

### Mistake 数据库关系
```
mistake_item (1) ── (N) mistake_practice
mistake_item (1) ── (N) process_log
```

### Homework 数据库关系
```
homework (1) ── (1) homework_detail
homework (1) ── (N) homework_process_log
```

### Vocabulary 数据库关系
```
vocabulary (1) ── (N) vocabulary_meaning
```

---

## 索引设计

### Identity 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| password_credentials | idx_password_credentials_username | username | UNIQUE | 用户名唯一索引 |
| password_credentials | idx_password_credentials_account_id | account_id | - | 账户ID索引 |
| user_logins | idx_user_logins_provider | (provider_name, provider_user_id) | UNIQUE | 提供商联合唯一索引 |
| user_logins | idx_user_logins_account_id | account_id | - | 账户ID索引 |
| refresh_tokens | idx_refresh_tokens_token_value | token_value | UNIQUE | 令牌值唯一索引 |
| app_registrations | idx_app_registrations_app_id | app_id | UNIQUE | 应用ID唯一索引 |
| security_keys | idx_security_keys_key_id | key_id | UNIQUE | 密钥ID唯一索引 |
| otps | idx_otps_phone | phone | - | 手机号索引 |
| login_attempts | idx_login_attempts_username | username | UNIQUE | 用户名唯一索引 |
| login_histories | idx_login_histories_account_id | account_id | - | 账户ID索引 |
| login_histories | idx_login_histories_created_at | created_at | - | 创建时间索引 |
| login_histories | idx_login_histories_client_ip | client_ip | - | 客户端IP索引 |
| audit_logs | idx_audit_logs_target | (target_type, target_id, created_at) | - | 目标查询索引 |
| audit_logs | idx_audit_logs_actor | (actor_id, created_at) | - | 操作者查询索引 |
| audit_logs | idx_audit_logs_action | (action, created_at) | - | 操作查询索引 |
| audit_logs | idx_audit_logs_created_at | created_at | - | 创建时间索引 |

### Student 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| student_profile | idx_student_profile_name | name | - | 姓名索引 |
| student_user_mapping | pk_student_user_mapping | (student_id, user_id) | PK | 联合主键 |
| student_user_mapping | idx_student_user_mapping_user_id | user_id | - | 用户ID索引 |
| check_in | uq_check_in_student_date | (student_id, date) | UNIQUE | 学生+日期唯一索引 |
| check_in | idx_check_in_student_date | (student_id, date) | - | 学生+日期查询索引 |
| check_in_item | idx_check_in_item_check_in_id | check_in_id | - | 打卡记录ID索引 |
| student_open_subjects | uq_student_open_subjects_student_subject | (student_id, subject) | UNIQUE | 学生+学科唯一索引 |
| student_open_subjects | idx_student_open_subjects_student_date | (student_id, open_start_date, open_end_date) | - | 学生+日期范围索引 |
| image_upload_record | idx_image_upload_record_student_id | student_id | - | 学生ID索引 |
| image_upload_record | idx_image_upload_record_student_status | (student_id, status) | - | 学生+状态索引 |
| image_upload_record | idx_image_upload_record_status_created_at | (status, created_at) | - | 状态+时间索引 |
| image_fingerprint | idx_image_fingerprint_hash_student | (hash, student_id) | - | 哈希+学生索引 |
| image_fingerprint | idx_image_fingerprint_upload_record_id | upload_record_id | - | 上传记录ID索引 |

### Question Bank 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| knowledge | idx_knowledge_name_subject_grade | (name, subject, grade) | UNIQUE | 名称+学科+年级唯一索引 |
| knowledge | idx_knowledge_parent_id | parent_id | - | 父知识点ID索引 |
| knowledge | idx_knowledge_subject_grade | (subject, grade) | - | 学科+年级查询索引 |
| question | idx_question_subject_grade | (subject, grade) | - | 学科+年级查询索引 |
| question | idx_question_student_id | student_id | - | 学生ID索引 |
| question | idx_question_created_at | created_at | - | 创建时间索引 |
| question_knowledge | idx_question_knowledge_question_id | question_id | - | 题目ID索引 |
| question_knowledge | idx_question_knowledge_knowledge_id | knowledge_id | - | 知识点ID索引 |

### Mistake 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| mistake_item | idx_mistake_item_student_id | student_id | - | 学生ID索引 |
| mistake_item | idx_mistake_item_student_subject_grade_status | (student_id, subject, grade, review_status) | - | 学生+学科+年级+状态索引 |
| mistake_item | idx_mistake_item_source_upload_id | source_upload_id | - | 源上传ID索引 |
| mistake_item | idx_mistake_item_review_status | review_status | - | 审核状态索引 |
| mistake_item | idx_mistake_item_created_at | created_at | - | 创建时间索引 |
| mistake_practice | idx_mistake_practice_mistake_item_id | mistake_item_id | - | 错题ID索引 |
| mistake_practice | idx_mistake_practice_student_id | student_id | - | 学生ID索引 |
| mistake_practice | idx_mistake_practice_practice_date | practice_date | - | 练习时间索引 |
| process_log | idx_process_log_mistake_item_created_at | (mistake_item_id, created_at) | - | 错题ID+时间索引 |
| process_log | idx_process_log_created_at | created_at | - | 创建时间索引 |

### Homework 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| homework | idx_homework_student_id | student_id | - | 学生ID索引 |
| homework | idx_homework_student_subject_grade_status | (student_id, subject, grade, status) | - | 学生+学科+年级+状态索引 |
| homework | idx_homework_status | status | - | 状态索引 |
| homework | idx_homework_created_at | created_at | - | 创建时间索引 |
| homework_detail | idx_homework_detail_homework_id | homework_id | - | 作业ID索引 |
| homework_process_log | idx_homework_process_log_homework_created_at | (homework_id, created_at) | - | 作业ID+时间索引 |
| homework_process_log | idx_homework_process_log_created_at | created_at | - | 创建时间索引 |

### Vocabulary 数据库索引

| 表名 | 索引名 | 字段 | 类型 | 说明 |
|-----|-------|------|------|------|
| vocabulary | idx_vocabulary_word | word | UNIQUE | 单词唯一索引 |
| vocabulary_meaning | idx_vocabulary_meaning_vocabulary_id | vocabulary_id | - | 词汇ID索引 |
| vocabulary_meaning | idx_vocabulary_meaning_book_id | book_id | - | 词汇本ID索引 |

---

## 设计规范

### 命名规范
- 表名使用小写字母，单词之间用下划线分隔（snake_case）
- 字段名使用小写字母，单词之间用下划线分隔（snake_case）
- 主键命名为 `id`，使用 UUID 类型
- 外键命名为 `{表名}_id`
- 索引命名为 `idx_{表名}_{字段名}`，复合索引用下划线连接字段名

### 数据类型规范
- 主键：UUID
- 时间戳：TIMESTAMPTZ（带时区）
- 布尔值：BOOLEAN
- 整数：INTEGER
- 字符串：根据长度使用 VARCHAR(n)，长文本使用 TEXT
- JSON 数据：JSONB（PostgreSQL）
- 日期：DATE
- 金额：DECIMAL（如需要）

### 通用字段规范
- `created_at`：记录创建时间，默认当前时间
- `updated_at`：记录更新时间，自动更新
- `is_active`：是否启用/删除标记（软删除）

### 外键约束
- 外键必须添加 ON DELETE CASCADE 或 ON DELETE SET NULL 策略
- 逻辑关联（跨数据库）不使用外键约束

### 索引设计原则
- 主键自动创建索引
- 外键字段必须创建索引
- 频繁查询的过滤条件字段创建索引
- 排序字段创建索引
- 组合索引遵循最左前缀原则
