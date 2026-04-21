# 数据库设计

## 表结构概览

| 表名 | 说明 |
|---|---|
| `accounts` | 用户账户主表 |
| `password_credentials` | 用户名/密码凭据 |
| `user_logins` | 外部登录绑定（微信、短信等） |
| `refresh_tokens` | 刷新令牌（支持吊销） |
| `app_registrations` | 业务系统注册与回调配置 |
| `security_keys` | RSA 密钥对（私钥 AES-GCM 加密存储） |

## 实体详情

### accounts

用户账户主表，仅包含通用身份属性，凭据信息存储在独立表中。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `is_active` | boolean | 账户是否激活 |
| `created_at` | timestamp | 创建时间 |
| `remark` | varchar(500) | 管理备注 |

### password_credentials

用户名/密码凭据表，支持一个账户绑定多个用户名。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联账户 |
| `username` | varchar(100) | 用户名（唯一） |
| `password_hash` | varchar(256) | BCrypt 密码哈希 |
| `created_at` | timestamp | 创建时间 |

索引：`username`（唯一），`account_id`

### user_logins

外部登录绑定表，用于微信、短信等第三方登录方式。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联账户 |
| `provider_name` | varchar(100) | 提供商名称（如 WeChat、Sms） |
| `provider_user_id` | varchar(256) | 提供商用户标识（如 OpenId、手机号） |

索引：`(provider_name, provider_user_id)`（唯一），`account_id`

### refresh_tokens

刷新令牌表，存储随机字符串（非 JWT），支持吊销和过期清理。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `account_id` | UUID | 关联账户 |
| `token_value` | varchar(128) | 令牌值（Base64 随机字符串） |
| `expires_at` | timestamp | 过期时间 |
| `is_revoked` | boolean | 是否已吊销 |
| `created_at` | timestamp | 创建时间 |

索引：`token_value`（唯一）

### app_registrations

业务系统注册表，支持动态回调权限注入。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `app_id` | varchar(100) | 应用标识（唯一） |
| `app_secret_hash` | varchar(256) | BCrypt 哈希后的应用密钥 |
| `app_name` | varchar(200) | 应用名称 |
| `callback_url` | varchar(500) | 权限回调地址 |
| `is_active` | boolean | 是否激活 |
| `created_at` | timestamp | 创建时间 |
| `callback_expires_at` | timestamp | 回调注册过期时间 |

索引：`app_id`（唯一）

### security_keys

RSA 密钥对存储表，私钥使用 AES-GCM 加密后存储。

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | UUID | 主键 |
| `key_id` | varchar(100) | 密钥标识（JWKS 的 kid） |
| `public_key_exponent` | varchar(4096) | RSA 公钥指数（Base64） |
| `public_key_modulus` | varchar(2048) | RSA 公钥模数（Base64） |
| `encrypted_private_key_exponent` | varchar(4096) | 加密后的私钥指数（AES-GCM） |
| `encrypted_private_key_params` | varchar(4096) | 加密后的私钥参数 P、Q（AES-GCM） |
| `encryption_salt` | varchar(256) | AES-GCM 加密盐值 |
| `created_at` | timestamp | 创建时间 |
| `expires_at` | timestamp | 过期时间 |
| `is_active` | boolean | 是否为当前签名密钥 |

索引：`key_id`（唯一）
