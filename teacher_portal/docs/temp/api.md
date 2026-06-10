# Teacher Portal REST API 文档

## 概述

Teacher Portal 提供了完整的 REST API，用于教师管理、错题审核、学生管理等功能。

**Base URL**: `http://localhost:5004`

---

## 认证说明

大多数 API 需要 Bearer Token 认证，从 Identity Service 获取。部分管理员 API 需要 `X-Admin-Key` 请求头。

---

## 目录

1. [认证接口 (AuthController)](#authcontroller)
2. [管理员接口 (AdminController)](#admincontroller)
3. [枚举选项接口 (EnumOptionsController)](#enumoptionscontroller)
4. [图片接口 (ImageController)](#imagecontroller)
5. [错题接口 (MistakeController)](#mistakecontroller)
6. [学生接口 (StudentController)](#studentcontroller)

---

## AuthController

认证相关接口。

### POST /api/auth/send-sms-code

发送短信验证码。

**请求头**:
```
Content-Type: application/json
```

**请求体**:
```json
{
  "phone": "13800138000"
}
```

**响应**:
```json
{
  "success": true,
  "message": "验证码已发送"
}
```

---

### POST /api/auth/sms-login

使用短信验证码登录。

**请求头**:
```
Content-Type: application/json
```

**请求体**:
```json
{
  "phone": "13800138000",
  "code": "123456"
}
```

**响应**:
```json
{
  "success": true,
  "accessToken": "eyJhbG...",
  "refreshToken": "dGhpcyBp...",
  "expiresIn": 3600,
  "expiresAt": "2026-06-01T12:00:00Z",
  "isTeacher": true,
  "userInfo": {
    "userId": "user-123",
    "username": "teacher1",
    "phone": "13800138000",
    "authMethod": "sms",
    "roles": ["teacher"],
    "subjects": [1, 2],
    "subjectsName": ["语文", "数学"]
  },
  "hasStudent": true,
  "students": [
    {
      "id": "student-1",
      "name": "张三",
      "grade": 1,
      "gradeName": "一年级",
      "isDefault": true
    }
  ]
}
```

---

### POST /api/auth/callback

Identity Service 回调接口，用于角色验证。

**请求头**:
```
Content-Type: application/json
```

**请求体**:
```json
{
  "userId": "user-123"
}
```

**响应**:
```json
{
  "roles": ["teacher"]
}
```

---

### POST /api/auth/sso

单点登录，处理从其他应用跳转过来的登录请求。

---

### GET /api/auth/check-teacher

检查用户是否是教师（需要管理员权限）。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**请求参数**:
- `userId` (可选): 用户ID
- `phone` (可选): 手机号

**响应**:
```json
{
  "isTeacher": true
}
```

---

### GET /api/auth/me

获取当前登录用户信息。

**请求头**:
```
Authorization: Bearer {token}
```

**响应**: 同 `/api/auth/sms-login` 的响应格式。

---

## AdminController

管理员相关接口，所有接口都需要 `X-Admin-Key` 请求头。

### GET /api/admin/teachers

获取所有教师列表。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true,
  "data": [
    {
      "id": 1,
      "userId": "user-123",
      "phone": "13800138000",
      "username": "teacher1",
      "subjects": [1, 2],
      "createdAt": "2026-05-01T00:00:00Z",
      "updatedAt": "2026-05-01T00:00:00Z"
    }
  ]
}
```

---

### POST /api/admin/teachers

添加教师。

**请求头**:
```
X-Admin-Key: {admin-key}
Content-Type: application/json
```

**请求体**:
```json
{
  "phone": "13800138000",
  "username": "teacher1",
  "subjects": [1, 2]
}
```

**响应**:
```json
{
  "success": true,
  "data": {
    "id": 1,
    "userId": null,
    "phone": "13800138000",
    "username": "teacher1",
    "subjects": [1, 2],
    "createdAt": "2026-05-01T00:00:00Z",
    "updatedAt": "2026-05-01T00:00:00Z"
  }
}
```

---

### POST /api/admin/teachers/by-user

通过用户ID添加教师。

**请求头**:
```
X-Admin-Key: {admin-key}
Content-Type: application/json
```

**请求体**:
```json
{
  "userId": "user-123",
  "phone": "13800138000",
  "username": "teacher1",
  "subjects": [1, 2]
}
```

**响应**:
```json
{
  "success": true,
  "data": { ... },
  "message": "Linked existing phone record to userId"
}
```

---

### DELETE /api/admin/teachers/by-user/{userId}

通过用户ID删除教师。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true
}
```

---

### DELETE /api/admin/teachers/{phone}

通过手机号删除教师。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true
}
```

---

### GET /api/admin/identity-users

搜索 Identity Service 用户。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**请求参数**:
- `keyword` (可选): 搜索关键词
- `page` (可选): 页码，默认 1
- `pageSize` (可选): 每页数量，默认 20

**响应**:
```json
{
  "success": true,
  "data": [
    {
      "userId": "user-123",
      "username": "user1",
      "phone": "13800138000",
      "displayName": "用户1",
      "isActive": true,
      "isTeacher": false
    }
  ],
  "total": 1,
  "page": 1,
  "pageSize": 20
}
```

---

### POST /api/admin/identity-users/{userId}/grant-teacher

授予用户教师角色。

**请求头**:
```
X-Admin-Key: {admin-key}
Content-Type: application/json
```

**请求体**:
```json
{
  "subjects": [1, 2]
}
```

**响应**:
```json
{
  "success": true,
  "data": { ... }
}
```

---

### POST /api/admin/identity-users/{userId}/revoke-teacher

撤销用户教师角色。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true
}
```

---

### GET /api/admin/teachers/{userId}/subjects

获取教师的科目。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true,
  "data": [1, 2]
}
```

---

### PUT /api/admin/teachers/{userId}/subjects

设置教师的科目。

**请求头**:
```
X-Admin-Key: {admin-key}
Content-Type: application/json
```

**请求体**:
```json
{
  "subjects": [1, 2, 3]
}
```

**响应**:
```json
{
  "success": true,
  "data": { ... }
}
```

---

### POST /api/admin/teachers/{userId}/subjects/{subject}

为教师添加科目。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true,
  "data": { ... }
}
```

---

### DELETE /api/admin/teachers/{userId}/subjects/{subject}

移除教师的科目。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true,
  "data": { ... }
}
```

---

### GET /api/admin/available-subjects

获取可用科目列表。

**请求头**:
```
X-Admin-Key: {admin-key}
```

**响应**:
```json
{
  "success": true,
  "data": [
    { "value": 1, "name": "语文" },
    { "value": 2, "name": "数学" },
    { "value": 3, "name": "英语" },
    { "value": 4, "name": "物理" },
    { "value": 5, "name": "化学" },
    { "value": 6, "name": "生物" },
    { "value": 7, "name": "历史" },
    { "value": 8, "name": "地理" },
    { "value": 9, "name": "政治" }
  ]
}
```

---

## EnumOptionsController

获取枚举选项。

### GET /api/enum-options

获取所有枚举选项。

**响应**:
```json
{
  "uploadStatuses": [...],
  "grades": [...],
  "subjects": [...],
  "reviewStatuses": [...],
  "errorTypes": [...]
}
```

每个选项的格式:
```json
{
  "key": 1,
  "value": "chinese",
  "displayName": "语文"
}
```

---

## ImageController

图片相关接口。

### GET /api/image

获取图片。

**请求参数**:
- `path`: 图片路径
- `size` (可选): 图片尺寸，可选值: `small`, `thumbnail`, `medium`, `full`

**响应**: 图片二进制数据。

---

## MistakeController

错题审核相关接口。

### GET /api/mistake/pending-reviews

获取待审核的上传记录列表。

**请求头**:
```
Authorization: Bearer {token}
```

**请求参数**:
- `page` (可选): 页码，默认 1
- `pageSize` (可选): 每页数量，默认 10，最大 50
- `subjects` (可选): 科目筛选，逗号分隔，如 `1,2`

**响应**:
```json
{
  "success": true,
  "total": 10,
  "totalPages": 2,
  "page": 1,
  "pageSize": 10,
  "data": [
    {
      "sourceUploadId": "upload-1",
      "studentId": "student-1",
      "subject": 1,
      "subjectName": "语文",
      "grade": 1,
      "gradeName": "一年级",
      "pendingCount": 5,
      "totalCount": 10,
      "earliestCreatedAt": "2026-05-01T00:00:00Z"
    }
  ]
}
```

---

### GET /api/mistake/review-detail/{sourceUploadId}

获取上传记录的审核详情。

**请求头**:
```
Authorization: Bearer {token}
```

**响应**:
```json
{
  "success": true,
  "sourceUploadId": "upload-1",
  "items": [
    {
      "id": "mistake-1",
      "studentId": "student-1",
      "subject": 1,
      "subjectName": "语文",
      "grade": 1,
      "gradeName": "一年级",
      "sourceUploadId": "upload-1",
      "sourceRegions": [
        {
          "sourceImagePath": "path/to/image.jpg",
          "boundingBox": {
            "x1": 0,
            "y1": 0,
            "x2": 100,
            "y2": 100
          }
        }
      ],
      "reviewStatus": 1,
      "reviewStatusName": "待审核",
      "reviewerId": null,
      "reviewedAt": null,
      "reviewComment": null,
      "type": 1,
      "errorTypeName": "计算错误",
      "createdAt": "2026-05-01T00:00:00Z"
    }
  ]
}
```

---

### POST /api/mistake/review-item

审核错题条目。

**请求头**:
```
Authorization: Bearer {token}
Content-Type: application/json
```

**请求体**:
```json
{
  "id": "mistake-1",
  "reviewStatus": 2,
  "reviewComment": "审核通过",
  "grade": 1
}
```

- `reviewStatus`: 2 = 通过, 3 = 驳回

**响应**:
```json
{
  "success": true
}
```

---

### POST /api/mistake/add-item

添加错题条目。

**请求头**:
```
Authorization: Bearer {token}
Content-Type: application/json
```

**请求体**:
```json
{
  "studentId": "student-1",
  "subject": 1,
  "grade": 1,
  "sourceUploadId": "upload-1",
  "comments": "备注",
  "sourceRegions": [
    {
      "sourceImagePath": "path/to/image.jpg",
      "boundingBox": {
        "x1": 0,
        "y1": 0,
        "x2": 100,
        "y2": 100
      }
    }
  ]
}
```

**响应**:
```json
{
  "success": true,
  "id": "mistake-2"
}
```

---

### POST /api/mistake/complete-review

完成上传记录的审核。教师调用此接口后，系统会自动完成以下工作：

1. 校验 `sourceUploadId` 下不存在 `PendingReview` 状态的错题。
2. 对每条 `Confirmed` 错题：
   - 将 `uploads/` 下的图片复制到 `mistakes/` 路径。
   - 更新 `mistake_item.source_regions` 中的 `sourceImagePath` 为 `mistakes/...`。
   - 删除 OSS 中 `uploads/` 副本。
3. 对每条 `Rejected` 错题：不复制图片。
4. **跨服务调用** `Student.RemoveImagesFromRecord`，从 `image_upload_record.image_paths` 中移除被审核的全部图片。
5. 当 `image_upload_record.image_paths` 清空时，整条上传记录自动删除（连带 `image_fingerprint` 和 OSS 文件）。

**请求头**:
```
Authorization: Bearer {token}
Content-Type: application/json
```

**请求体**:
```json
{
  "sourceUploadId": "upload-1"
}
```

**响应**:
```json
{
  "success": true
}
```

> **教师不感知**：图片迁移和上传记录清理全部由 Mistake 服务 + Student 服务协作完成，Teacher Portal 不需要任何额外调用。

---

### GET /api/mistake/list

获取学生错题列表。

**请求头**:
```
Authorization: Bearer {token}
```

**请求参数**:
- `studentId`: 学生ID
- `page` (可选): 页码，默认 1
- `pageSize` (可选): 每页数量，默认 10，最大 50
- `subject` (可选): 科目筛选，逗号分隔

**响应**:
```json
{
  "success": true,
  "total": 10,
  "totalPages": 2,
  "page": 1,
  "pageSize": 10,
  "data": [
    {
      "id": "mistake-1",
      "reviewStatus": 2,
      "sourceUploadId": "upload-1",
      "createdAt": "2026-05-01T00:00:00Z",
      "subject": 1,
      "subjectName": "语文",
      "grade": 1,
      "gradeName": "一年级",
      "type": 1,
      "errorTypeName": "计算错误",
      "thumbnailUrl": "/api/image?path=...&size=small",
      "imageUrl": "/api/image?path=...&size=medium",
      "imageCount": 1,
      "thumbnailUrls": ["/api/image?path=...&size=small"],
      "imageUrls": ["/api/image?path=...&size=large"]
    }
  ]
}
```

---

### GET /api/mistake/{id}

获取错题详情。

**请求头**:
```
Authorization: Bearer {token}
```

**响应**: 同 `/api/mistake/review-detail/{sourceUploadId}`

---

### POST /api/mistake/{id}/return

退回错题。

**请求头**:
```
Authorization: Bearer {token}
Content-Type: application/json
```

**请求参数**:
- `studentId`: 学生ID

**请求体**:
```json
{
  "returnReason": "图片不清晰"
}
```

**响应**:
```json
{
  "success": true,
  "message": "退回成功"
}
```

---

## StudentController

学生管理相关接口。

### POST /api/student/set-default

设置默认学生。

**请求头**:
```
Authorization: Bearer {token}
Content-Type: application/json
```

**请求体**:
```json
{
  "studentId": "student-1"
}
```

**响应**:
```json
{
  "success": true,
  "message": "设置成功"
}
```

---

## 其他接口

### GET /

服务健康检查。

**响应**:
```
Teacher Portal WebApi is running.
```

---

### GET /health

健康检查接口。

**响应**:
```
healthy
```

---

## 附录：科目代码

| 代码 | 名称 |
|------|------|
| 1 | 语文 |
| 2 | 数学 |
| 3 | 英语 |
| 4 | 物理 |
| 5 | 化学 |
| 6 | 生物 |
| 7 | 历史 |
| 8 | 地理 |
| 9 | 政治 |

---

## 附录：审核状态

| 代码 | 名称 |
|------|------|
| 1 | 待审核 |
| 2 | 已通过 |
| 3 | 已驳回 |
