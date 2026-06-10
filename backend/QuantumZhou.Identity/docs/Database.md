# Database Design

> **已过时**：本文档缺少 `login_histories`、`audit_logs` 表以及 `accounts`、`refresh_tokens` 等表的新增字段。
> 请以 [database/README.md](./database/README.md) 为唯一事实源，本文档仅作历史参考保留。

## Table Overview

| Table Name | Description |
|---|---|
| `accounts` | 用户账户主表 |
| `password_credentials` | 用户名/密码凭证表 |
| `user_logins` | 外部登录绑定（微信、Google 等） |
| `refresh_tokens` | 刷新令牌（支持撤销） |
| `app_registrations` | 业务系统注册和回调配置 |
| `security_keys` | RSA 密钥对（私钥使用 AES-GCM 加密） |
| `otps` | 短信登录一次性密码记录 |
| `login_attempts` | 登录尝试跟踪和锁定记录 |

## Entity Details

### accounts

用户账户主表，仅包含通用身份属性。凭证信息存储在单独的表中。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `is_active` | boolean | 账户是否活跃（非活跃账户无法登录） |
| `created_at` | datetimeoffset | 账户创建时间 |
| `remark` | varchar(500) | 管理员备注，用于标识账户用途或所有者 |

### password_credentials

用户名/密码凭证表，支持一个账户绑定多个用户名。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联的账户 |
| `username` | varchar(100) | 用户名（唯一） |
| `password_hash` | varchar(256) | BCrypt/Argon2 密码哈希 |
| `created_at` | datetimeoffset | 凭证创建时间 |

索引：`username`（唯一）、`account_id`

### user_logins

外部登录绑定表，用于第三方登录方式（如微信、Google）。一个账户可以有多个外部登录绑定。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联的账户 |
| `provider_name` | varchar(100) | 提供商名称（如 WeChat、Google） |
| `provider_user_id` | varchar(256) | 提供商用户唯一标识（如微信 OpenId） |

索引：`(provider_name, provider_user_id)`（唯一）、`account_id`

### refresh_tokens

刷新令牌表，存储随机字符串（非 JWT），支持撤销和过期清理。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联的账户 |
| `token_value` | varchar(128) | 令牌值（Base64 随机字符串，非 JWT） |
| `expires_at` | datetimeoffset | 令牌过期时间 |
| `created_at` | datetimeoffset | 令牌创建时间 |
| `is_revoked` | boolean | 是否已撤销（手动登出或账户异常） |

索引：`token_value`（唯一）

### app_registrations

业务系统注册表，支持基于动态回调的权限注入。业务系统启动时注册 AppId/AppSecret 和回调地址，Identity 在登录后回调获取用户权限并注入 JWT。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `app_id` | varchar(100) | 应用唯一标识 |
| `app_secret_hash` | varchar(256) | BCrypt 哈希的应用密钥 |
| `app_name` | varchar(200) | 业务系统显示名称（如 OrderService、StudySystem） |
| `callback_url` | varchar(500) | 回调地址，Identity 登录后回调获取用户权限 |
| `is_active` | boolean | 是否活跃 |
| `created_at` | datetimeoffset | 注册时间 |
| `callback_expires_at` | datetimeoffset | 回调注册过期时间（可为空） |

索引：`app_id`（唯一）

### security_keys

RSA 密钥对表，用于签名 JWT。私钥使用主密钥（RSA_MASTER_KEY）加密后存储。公钥通过 /.well-known/jwks 暴露给下游服务验证 JWT。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `key_id` | varchar(100) | 密钥唯一标识（JWKS 中的 kid） |
| `public_key_exponent` | varchar(4096) | RSA 公钥指数（Base64，用于 JWKS） |
| `public_key_modulus` | varchar(2048) | RSA 公钥模数（Base64，用于 JWKS） |
| `encrypted_private_key_params` | varchar(4096) | AES-GCM 加密的 RSA 私钥参数 P、Q（Base64） |
| `encryption_salt` | varchar(256) | AES-GCM 加密盐值（Base64） |
| `created_at` | datetimeoffset | 密钥创建时间 |
| `expires_at` | datetimeoffset | 密钥过期时间（过期后自动生成新密钥） |
| `is_active` | boolean | 是否为当前用于签名的活跃密钥 |

索引：`key_id`（唯一）

### otps

一次性密码记录，用于短信登录。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `phone` | varchar(20) | 手机号 |
| `code` | varchar(10) | 验证码 |
| `expires_at` | datetimeoffset | 验证码过期时间 |
| `attempts` | integer | 验证尝试次数 |
| `lockout_until` | datetimeoffset | 锁定过期时间 |
| `created_at` | datetimeoffset | 记录创建时间 |

索引：`phone`

### login_attempts

登录尝试跟踪和账户锁定记录。

| Field | Type | Description |
|---|---|---|
| `id` | UUID | 主键 |
| `username` | varchar(100) | 用户名或手机号 |
| `last_attempt_at` | datetimeoffset | 最后一次尝试时间 |
| `failed_attempts` | integer | 连续失败次数 |
| `lockout_until` | datetimeoffset | 锁定过期时间（可为空，表示未锁定） |

索引：`username`（唯一）
