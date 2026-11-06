# User Portal REST API 文档

## 概述

User Portal 是学生端的 Web 应用，提供错题上传、查看、管理等功能。

**Base URL**: `http://localhost:5003`

**认证方式**: JWT Bearer Token

### 学生归属校验

学生端请求中的 `studentId` 只能是当前账户可访问的学生（由学生信息服务按账户返回）。以下端点在 BFF 校验归属，并只把服务端规范学生 ID（大小写以服务端为准）转发给下游：

| 端点 | 学生来源 |
|------|----------|
| `GET /api/pending/list`、`POST /api/pending/batch-status` | 查询参数 `studentId` |
| `GET /api/upload-record/list`、`GET`/`DELETE /api/upload-record/{id}`、`DELETE /api/upload-record/{id}/image/{imageIndex}`、`POST /api/upload-record/{id}/resubmit` | 查询参数 `studentId` |
| `POST /api/image/upload`、`POST /api/image/check-images`、`POST /api/upload-record/{id}/append-images` | 请求体 `studentId`（若同时带查询参数，两者必须一致） |
| `GET /api/mistake/list` | 查询参数 `studentId` |
| `GET`/`DELETE /api/mistake/{id}` | 错题条目自身所属学生 |

拒绝时返回 HTTP 403，且不调用 Student / Mistake 的业务操作（错题详情与删除只先读取条目，删除不会执行）：

```json
{
  "success": false,
  "errorCode": "STUDENT_FORBIDDEN",
  "message": "无权访问该学生的数据"
}
```

拒绝情形：学生不属于当前账户、学生信息服务失败（失败即拒绝）、令牌缺少账户 ID、查询与请求体学生不一致、重复的 `studentId` 查询参数；对上表前三行（上传共享端点），缺少 `studentId` 也返回 403（原为 400）。`GET /api/mistake/list` 缺少 `studentId` 仍返回 400。对他人错题删除时先返回 403，不会透露其是否已确认。`POST /api/image/upload-part` 与匿名 `GET /api/image` 不绑定学生，行为不变。

---

## AI Tutor API

Authenticated `POST /api/ai-tutor/problems/recognize`, `POST /api/ai-tutor/problems/solve` and incremental `POST /api/ai-tutor/tutoring/chat` adapt the fixed provider v0.1.2 contract. Solve returns three plaintext strings `{answer,steps,points}`; recognize and solve are optional and direct chat needs neither. The [authoritative adapter guide](./modules/AiTutor/JsonAdapter.md) defines input/output fields, limits, safe errors, cancellation, no-store and optional configuration. No student/record ID is accepted; existing ownership boundaries remain in force. The [student conversation UI](./modules/AiTutor/Conversation.md) uses only direct chat with transient completed history and original user images.

## 目录

1. [认证相关 API](#认证相关-api)
2. [图片相关 API](#图片相关-api)
3. [错题相关 API](#错题相关-api)
4. [学生相关 API](#学生相关-api)
5. [上传记录相关 API](#上传记录相关-api)

---

## 认证相关 API

### Self-service password change

`POST /api/auth/change-password` requires the current Bearer session with `auth_method=Password` and JSON `{ currentPassword, newPassword }`. The [shared contract](../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change) defines all response codes/messages, no-store and cancellation behavior. Caller responsibilities and local authentication flow are in [student authentication](./modules/Auth/Login.md).

### 密码登录、短信登录与验证码发送

两种登录均允许匿名访问，使用同一 `LoginResponse` 和关联学生流程。请求字段、成功响应及失败语义的唯一合同见[学生端认证](./modules/Auth/Login.md)。

| 接口 | JSON 请求示例 |
|---|---|
| `POST /api/auth/password-login` | `{ "username": "student-account", "password": "example-password" }` |
| `POST /api/auth/sms-login` | `{ "phone": "13800138000", "code": "123456" }` |
| `POST /api/auth/send-sms-code` | `{ "phone": "13800138000" }` |

---

### 学生登录页激励语

**接口**: `GET /api/auth/login-quote`（匿名）

学生登录页的激励语：从 Student 轮换池随机取一句启用的激励语，`{ success: true, data: { text } }`；池为空或 Student 不可用时 `text` 为 null，页面保留默认文案。`Cache-Control: no-store`。详见 [Login Quotes](../../services/ruoyu.student/docs/modules/LoginQuotes.md)。

### 获取当前用户信息

**接口**: `GET /api/auth/me`

**认证**: 需要 Bearer Token

**响应示例**:

```json
{
  "success": true,
  "userInfo": {
    "userId": "user-123",
    "username": "张三",
    "authMethod": "token"
  },
  "hasStudent": true,
  "students": [
    {
      "id": "student-456",
      "name": "张三",
      "grade": 1,
      "gradeName": "一年级",
      "isDefault": true
    }
  ]
}
```

---

### 检查是否为教师

**接口**: `GET /api/auth/check-teacher`

**认证**: 需要 Bearer Token

**响应示例**:

```json
{
  "isTeacher": false
}
```

---

### 获取教师门户配置

**接口**: `GET /api/auth/teacher-portal-config`

**认证**: 无需认证

**响应示例**:

```json
{
  "url": "",
  "ssoPath": "/api/auth/sso"
}
```

---

## 图片相关 API

### 上传图片片段

**接口**: `POST /api/image/upload-part`

**认证**: 需要 Bearer Token

**请求格式**: multipart/form-data

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| file | file | 是 | 图片文件，最大 15MB |

**响应示例**:

```json
{
  "partId": "a1b2c3d4e5f6",
  "ossPath": "uploads/staging/a1b2c3d4e5f6/upload.jpg",
  "size": 1024000
}
```

---

### 提交图片上传

**接口**: `POST /api/image/upload`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| partIds | array | 是 | 上传片段 ID 数组（**最多 9 个**） |

**请求示例**:

```json
{
  "studentId": "student-456",
  "partIds": ["a1b2c3d4e5f6", "g7h8i9j0k1l2"]
}
```

**响应示例**:

```json
{
  "success": true,
  "message": "上传成功",
  "uploadRecordId": "record-789",
  "imageCount": 2,
  "duplicates": [
    {
      "imageIndex": 1,
      "uploadRecordId": "record-000",
      "createdAt": "2024-01-01T00:00:00Z"
    }
  ]
}
```

**约束**：
- `partIds` 元素数量 ≤ 9（服务端强校验）。
- 上传成功后，`image_upload_record` 进入 `Completed` 状态，系统自动触发 VL 模型分析（若可用）；VL 不可用时由管理员手动分配。

---

### 检查图片是否已存在

**接口**: `POST /api/image/check-images`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| imageHashes | array | 是 | 图片哈希数组 |

**请求示例**:

```json
{
  "studentId": "student-456",
  "imageHashes": ["hash-1", "hash-2"]
}
```

**响应示例**:

```json
{
  "results": [
    {
      "imageIndex": 0,
      "exists": true,
      "uploadRecordId": "record-000",
      "createdAt": "2024-01-01T00:00:00Z"
    },
    {
      "imageIndex": 1,
      "exists": false,
      "uploadRecordId": "",
      "createdAt": ""
    }
  ]
}
```

---

### 获取图片

**接口**: `GET /api/image`

**认证**: 无需认证

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| path | string | 是 | 图片路径 |
| size | string | 否 | 图片尺寸: full/medium/small/thumbnail |

**响应**: 图片文件流

---

## 错题相关 API

### 获取错题列表

**接口**: `GET /api/mistake/list`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| page | int | 否 | 页码，默认 1 |
| pageSize | int | 否 | 每页数量，默认 10，最大 50 |
| subject | int | 否 | 科目编码（1-9），如 1=语文、2=数学 |
| grade | int | 否 | 年级编码（1-12），如 7=初一、8=初二 |

**响应示例**:

```json
{
  "success": true,
  "total": 100,
  "totalPages": 10,
  "page": 1,
  "pageSize": 10,
  "data": [
    {
      "id": "mistake-123",
      "status": 3,
      "createdAt": "2024-01-01T00:00:00Z",
      "subject": 1,
      "subjectName": "数学",
      "grade": 1,
      "gradeName": "一年级",
      "thumbnailUrl": "/api/image?path=uploads/xxx.jpg&size=small",
      "imageUrl": "/api/image?path=uploads/xxx.jpg&size=medium",
      "imageCount": 1,
      "description": "错题描述",
      "thumbnailUrls": ["/api/image?path=uploads/xxx.jpg&size=small"]
    }
  ]
}
```

---

### 获取错题详情

**接口**: `GET /api/mistake/{id}`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 错题 ID |

**响应示例**:

```json
{
  "success": true,
  "data": {
    "id": "mistake-123",
    "status": 3,
    "statusName": "已确认",
    "createdAt": "2024-01-01T00:00:00Z",
    "subject": 1,
    "subjectName": "数学",
    "grade": 1,
    "gradeName": "一年级",
    "imageUrls": ["/api/image?path=uploads/xxx.jpg&size=medium"],
    "thumbnailUrls": ["/api/image?path=uploads/xxx.jpg&size=small"],
    "imageCount": 1,
    "description": "错题描述"
  }
}
```

---

### 删除错题

**接口**: `DELETE /api/mistake/{id}`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 错题 ID |

**响应示例**:

```json
{
  "success": true,
  "message": "删除成功"
}
```

---

## 学生相关 API

### 获取学生开通学科

**接口**: `GET /api/student/open-subjects`

**认证**: 需要 Bearer Token

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**响应示例**:

```json
{
  "success": true,
  "data": [
    {
      "subject": 1,
      "subjectName": "语文",
      "isActive": true
    },
    {
      "subject": 2,
      "subjectName": "数学",
      "isActive": true
    }
  ]
}
```

---

### 设置默认学生

**接口**: `POST /api/student/set-default`

**认证**: 需要 Bearer Token

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**请求示例**:

```json
{
  "studentId": "student-456"
}
```

**响应示例**:

```json
{
  "success": true,
  "message": "设置成功"
}
```

---

## 上传记录相关 API

### 获取待处理列表

**接口**: `GET /api/pending/list`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| page | int | 否 | 页码，默认 1；小于 1 时按 1 处理 |
| pageSize | int | 否 | 每页数量，默认 10，最大 50 |

**响应示例**:

```json
{
  "success": true,
  "total": 50,
  "totalPages": 5,
  "page": 1,
  "pageSize": 10,
  "data": [
    {
      "recordType": "upload",
      "sortOrder": 0,
      "id": "record-789",
      "status": "returned",
      "createdAt": "2024-01-01T00:00:00Z",
      "comments": "需要补充说明",
      "imageCount": 2,
      "thumbnailUrl": "/api/image?path=uploads/xxx.jpg&size=small",
      "imageUrl": "/api/image?path=uploads/xxx.jpg&size=medium",
      "thumbnailUrls": ["/api/image?path=uploads/xxx.jpg&size=small"],
      "imageUrls": ["/api/image?path=uploads/xxx.jpg&size=medium"]
    }
  ]
}
```

---

### 获取上传记录列表

**接口**: `GET /api/upload-record/list`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| page | int | 否 | 页码，默认 1 |
| pageSize | int | 否 | 每页数量，默认 10，最大 50 |
| category | string | 否 | 分类: pending |

**响应示例**:

```json
{
  "success": true,
  "total": 50,
  "totalPages": 5,
  "page": 1,
  "pageSize": 10,
  "data": [
    {
      "id": "record-789",
      "status": "processing",
      "createdAt": "2024-01-01T00:00:00Z",
      "imageCount": 2,
      "description": "错题上传",
      "failReason": null,
      "thumbnailUrl": "/api/image?path=uploads/xxx.jpg&size=small",
      "imageUrl": "/api/image?path=uploads/xxx.jpg&size=medium",
      "thumbnailUrls": ["/api/image?path=uploads/xxx.jpg&size=small"],
      "imageUrls": ["/api/image?path=uploads/xxx.jpg&size=medium"]
    }
  ]
}
```

---

### 获取上传记录详情

**接口**: `GET /api/upload-record/{id}`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 记录 ID |

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**响应示例**:

```json
{
  "success": true,
  "data": {
    "id": "record-789",
    "status": "processing",
    "createdAt": "2024-01-01T00:00:00Z",
    "imageCount": 2,
    "description": "错题上传",
    "failReason": null,
    "thumbnailUrl": "/api/image?path=uploads/xxx.jpg&size=small",
    "imageUrl": "/api/image?path=uploads/xxx.jpg&size=medium",
    "thumbnailUrls": ["/api/image?path=uploads/xxx.jpg&size=small"],
    "imageUrls": ["/api/image?path=uploads/xxx.jpg&size=medium"]
  }
}
```

---

### 从记录中删除图片

**接口**: `DELETE /api/upload-record/{id}/image/{imageIndex}`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 记录 ID |
| imageIndex | int | 是 | 图片索引 |

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**响应示例**:

```json
{
  "success": true,
  "message": "删除成功",
  "recordDeleted": false,
  "imageCount": 1
}
```

**响应字段说明**：
- `recordDeleted` (bool): 当上传记录中所有图片都被删除时为 `true`，整条记录被自动清理。
- `imageCount` (int): 剩余图片数。

---

### 删除上传记录

**接口**: `DELETE /api/upload-record/{id}`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 记录 ID |

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**响应示例**:

```json
{
  "success": true,
  "message": "删除成功"
}
```

---

### 追加图片到记录

**接口**: `POST /api/upload-record/{id}/append-images`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 记录 ID |

**请求参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |
| partIds | array | 是 | 上传片段 ID 数组 |

**请求示例**:

```json
{
  "studentId": "student-456",
  "partIds": ["a1b2c3d4e5f6"]
}
```

**响应示例**:

```json
{
  "success": true,
  "message": "追加成功",
  "imageCount": 3,
  "duplicates": []
}
```

> **设计说明**：上传记录接口不返回 `classification`、`subject`、`grade` 字段。上传记录作为"图片容器"，不携带业务分类属性。学科、年级、分类信息由下游业务实体（错题/作业条目）携带。管理员按图片粒度分配后，学生可通过错题列表查看分类结果。

---

### 再次提交已退回的上传记录

**接口**: `POST /api/upload-record/{id}/resubmit`

**认证**: 需要 Bearer Token

**403**: 学生归属校验失败，见[学生归属校验](#学生归属校验)

**路径参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| id | string | 是 | 记录 ID |

**Query 参数**:

| 字段 | 类型 | 必填 | 说明 |
|------|------|------|------|
| studentId | string | 是 | 学生 ID |

**响应示例（成功）**:

```json
{
  "success": true,
  "message": "已重新提交，等待处理"
}
```

**响应示例（状态不允许）**:

```json
{
  "success": false,
  "message": "记录状态不允许再次提交"
}
```

**响应示例（记录不存在）**:

```json
{
  "success": false,
  "message": "记录不存在或无权操作"
}
```

> **设计说明**：仅对 `Returned`(5) 状态的记录允许再次提交，调用 `ResetUploadRecordStatus` 把状态重置为 `Pending`(1) 并重新进入分析队列。不会创建新记录，复用现有记录 ID。

---

## 其他 API

### 健康检查

**接口**: `GET /health`

**认证**: 无需认证

**响应**:

```
healthy
```

---

## 错误状态码

| 状态码 | 说明 |
|--------|------|
| 200 | 成功 |
| 400 | 请求参数错误 |
| 401 | 未授权 |
| 403 | 无权访问该学生的数据（`STUDENT_FORBIDDEN`），见[学生归属校验](#学生归属校验) |
| 502 | 下游服务调用失败 |

