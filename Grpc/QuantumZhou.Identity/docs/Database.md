# Database Design

## Table Overview

| Table Name | Description |
|---|---|
| `accounts` | User account master table |
| `password_credentials` | Username/password credentials |
| `user_logins` | External login bindings (WeChat, SMS, etc.) |
| `refresh_tokens` | Refresh tokens (supports revocation) |
| `app_registrations` | Business system registration and callback configuration |
| `security_keys` | RSA key pairs (private key encrypted with AES-GCM) |
| `otps` | One-time password records for SMS login |
| `login_attempts` | Login attempt tracking and lockout records |

## Entity Details

### accounts

User account master table, containing only generic identity attributes. Credential information is stored in separate tables.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `is_active` | boolean | Whether the account is active |
| `created_at` | timestamp | Creation time |
| `remark` | varchar(500) | Admin remark |

### password_credentials

Username/password credential table, supports multiple usernames bound to one account.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `account_id` | UUID | Associated account |
| `username` | varchar(100) | Username (unique) |
| `password_hash` | varchar(256) | BCrypt password hash |
| `created_at` | timestamp | Creation time |

Indexes: `username` (unique), `account_id`

### user_logins

External login binding table, used for third-party login methods such as WeChat and SMS.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `account_id` | UUID | Associated account |
| `provider_name` | varchar(100) | Provider name (e.g., WeChat, Sms) |
| `provider_user_id` | varchar(256) | Provider user identifier (e.g., OpenId, phone number) |

Indexes: `(provider_name, provider_user_id)` (unique), `account_id`

### refresh_tokens

Refresh token table, stores random strings (not JWT), supports revocation and expiration cleanup.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `account_id` | UUID | Associated account |
| `token_value` | varchar(128) | Token value (Base64 random string) |
| `expires_at` | timestamp | Expiration time |
| `is_revoked` | boolean | Whether revoked |
| `created_at` | timestamp | Creation time |

Indexes: `token_value` (unique)

### app_registrations

Business system registration table, supports dynamic callback permission injection.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `app_id` | varchar(100) | Application identifier (unique) |
| `app_secret_hash` | varchar(256) | BCrypt hashed application secret |
| `app_name` | varchar(200) | Application name |
| `callback_url` | varchar(500) | Permission callback URL |
| `is_active` | boolean | Whether active |
| `created_at` | timestamp | Creation time |
| `callback_expires_at` | timestamp | Callback registration expiration time |

Indexes: `app_id` (unique)

### security_keys

RSA key pair storage table, private key is encrypted with AES-GCM before storage.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `key_id` | varchar(100) | Key identifier (kid in JWKS) |
| `public_key_exponent` | varchar(4096) | RSA public key exponent (Base64) |
| `public_key_modulus` | varchar(2048) | RSA public key modulus (Base64) |
| `encrypted_private_key_params` | varchar(4096) | Encrypted private key parameters P, Q (AES-GCM) |
| `encryption_salt` | varchar(256) | AES-GCM encryption salt |
| `created_at` | timestamp | Creation time |
| `expires_at` | timestamp | Expiration time |
| `is_active` | boolean | Whether this is the current signing key |

Indexes: `key_id` (unique)

### otps

One-time password records for SMS login.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `phone` | varchar(20) | Phone number |
| `code` | varchar(10) | OTP code |
| `expires_at` | timestamp | Expiration time |
| `attempts` | integer | Number of verification attempts |
| `lockout_until` | timestamp | Lockout expiration time |
| `created_at` | timestamp | Creation time |

Indexes: `phone`

### login_attempts

Login attempt tracking and account lockout records.

| Field | Type | Description |
|---|---|---|
| `id` | UUID | Primary key |
| `username` | varchar(100) | Username or phone number |
| `last_attempt_at` | timestamp | Last attempt time |
| `failed_attempts` | integer | Consecutive failed attempts |
| `lockout_until` | timestamp | Lockout expiration time (null if not locked) |

Indexes: `username` (unique)
