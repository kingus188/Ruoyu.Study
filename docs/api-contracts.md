# API 合同文档

## 目录
- [1. 概述](#1-概述)
- [2. REST API 目录](#2-rest-api-目录)
  - [2.1 User Portal (用户门户)](#21-user-portal-用户门户)
  - [2.2 Teacher Portal (教师门户)](#22-teacher-portal-教师门户)
  - [2.3 Admin Portal (管理门户)](#23-admin-portal-管理门户)
  - [2.4 Identity (身份认证)](#24-identity-身份认证)
- [3. gRPC API 目录](#3-grpc-api-目录)
  - [3.1 Identity (身份认证)](#31-identity-身份认证)
  - [3.2 Student (学生管理)](#32-student-学生管理)
  - [3.3 Mistake (错题管理)](#33-mistake-错题管理)
  - [3.4 Homework (作业管理)](#34-homework-作业管理)
  - [3.5 QuestionBank (题库)](#35-questionbank-题库)
  - [3.6 Vocabulary (词汇)](#36-vocabulary-词汇)
- [4. 统一错误响应规范](#4-统一错误响应规范)
- [5. 关键接口示例](#5-关键接口示例)
  - [5.1 User Portal 示例](#51-user-portal-示例)
  - [5.2 Teacher Portal 示例](#52-teacher-portal-示例)
  - [5.3 Admin Portal 示例](#53-admin-portal-示例)

---

## 1. 概述

本文档定义了 Ruoyu.Study 系统的所有 API 接口规范，包括 REST API 和 gRPC API。系统采用微服务架构，前端通过 REST API 与各门户后端交互，后端通过 gRPC 与核心服务通信。

### 技术栈
- **REST API**: ASP.NET Core Web API
- **gRPC**: .NET gRPC
- **身份认证**: JWT Token

---

## 2. REST API 目录

### 2.1 User Portal (用户门户)

| 路径 | 方法 | 说明 | 控制器 |
|------|------|------|--------|
| `/api/user/auth/*` | 多种 | 用户认证相关 | `AuthController` |
| `/api/user/student/*` | 多种 | 学生信息管理 | `StudentController` |
| `/api/user/upload/*` | 多种 | 上传记录管理 | `UploadRecordController` |
| `/api/user/image/*` | 多种 | 图片处理 | `ImageController` |
| `/api/user/mistake/*` | 多种 | 错题管理 | `MistakeController` |

### 2.2 Teacher Portal (教师门户)

| 路径 | 方法 | 说明 | 控制器 |
|------|------|------|--------|
| `/api/teacher/auth/*` | 多种 | 教师认证相关 | `AuthController` |
| `/api/teacher/student/*` | 多种 | 学生管理 | `StudentController` |
| `/api/teacher/mistake/*` | 多种 | 错题审核 | `MistakeController` |
| `/api/teacher/image/*` | 多种 | 图片处理 | `ImageController` |
| `/api/teacher/enum-options/*` | GET | 枚举选项 | `EnumOptionsController` |
| `/api/teacher/admin/*` | 多种 | 管理功能 | `AdminController` |

### 2.3 Admin Portal (管理门户)

| 路径 | 方法 | 说明 | 控制器 |
|------|------|------|--------|
| `/api/admin/students/*` | 多种 | 学生管理 | `StudentsController` |
| `/api/admin/identity-accounts/*` | 多种 | 身份账户管理 | `IdentityAccountsController` |
| `/api/admin/mistake/*` | 多种 | 错题管理 | `MistakeController` |
| `/api/admin/oss-audit/*` | 多种 | OSS 审计 | `OssAuditController` |
| `/api/admin/oss-upload-record/*` | 多种 | 上传记录管理 | `OssUploadRecordController` |
| `/api/admin/image/*` | 多种 | 图片处理 | `ImageController` |
| `/api/admin/enum-options/*` | GET | 枚举选项 | `EnumOptionsController` |

### 2.4 Identity (身份认证)

| 路径 | 方法 | 说明 | 控制器 |
|------|------|------|--------|
| `/api/gateway/*` | 多种 | 网关接口 | `GatewayController` |
| `/api/admin/*` | 多种 | 身份管理 | `AdminController` |
| `/api/profile/*` | 多种 | 用户资料 | `ProfileController` |

---

## 3. gRPC API 目录

### 3.1 Identity (身份认证)

**包名**: `quantumzhou.identity.v1`

**服务**: `AuthGrpcService`

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `GetToken` | `GetTokenRequest` | `TokenResponse` | 获取 Token (OAuth2 grant_type 模式) |
| `RegisterCallback` | `RegisterCallbackRequest` | `RegisterCallbackResponse` | 注册回调接口 |
| `RevokeRefreshToken` | `RevokeRefreshTokenRequest` | `BoolResponse` | 撤销刷新令牌 |

**核心消息类型**:
- `GetTokenRequest`: 支持 password、sms、wechat_code、refresh_token 四种 grant_type
- `TokenResponse`: 包含 access_token、refresh_token、expires_in、user_info
- `UserInfo`: 用户信息，包含 user_id、username、phone、roles、permissions

### 3.2 Student (学生管理)

**包名**: `ruoyu.study.student.v1`

**服务 1**: `StudentLearningGrpcService` - 学生学习服务

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `CreateDailyCheckIn` | `CreateDailyCheckInRequest` | `DailyCheckInDto` | 创建每日签到 |
| `CompleteCheckIn` | `CompleteCheckInRequest` | `BoolResponse` | 完成签到项目 |
| `GetConsecutiveDays` | `IdRequest` | `ConsecutiveDaysResponse` | 获取连续签到天数 |
| `GetCheckInCalendar` | `GetCheckInCalendarRequest` | `CheckInCalendarResponse` | 获取签到日历 |
| `GetTodayCheckInStatus` | `IdRequest` | `TodayCheckInStatusResponse` | 获取今日签到状态 |
| `GetLearningStats` | `IdRequest` | `LearningStatsResponse` | 获取学习统计 |
| `UploadImages` | `UploadImagesRequest` | `UploadImagesResponse` | 上传图片 |
| `UploadImagesByPaths` | `UploadImagesByPathsRequest` | `UploadImagesResponse` | 通过路径上传图片 |
| `GetUploadRecord` | `GetUploadRecordRequest` | `UploadRecordDto` | 获取上传记录 |
| `GetUploadRecords` | `GetUploadRecordsRequest` | `UploadRecordsPageResult` | 获取上传记录列表 |
| `DeleteUploadRecord` | `DeleteUploadRecordRequest` | `BoolResponse` | 删除上传记录 |
| `RemoveImageFromRecord` | `RemoveImageFromRecordRequest` | `RemoveImageFromRecordResponse` | 从记录中移除图片 |
| `CheckImagesExist` | `CheckImagesExistRequest` | `CheckImagesExistResponse` | 检查图片是否存在 |
| `AppendImagesToRecord` | `AppendImagesToRecordRequest` | `AppendImagesToRecordResponse` | 追加图片到记录 |
| `MarkUploadRecordCompleted` | `MarkUploadRecordCompletedRequest` | `BoolResponse` | 标记上传记录完成 |
| `CreateReturnedRecord` | `CreateReturnedRecordRequest` | `UploadImagesResponse` | 创建退回记录 |
| `ResetUploadRecordStatus` | `ResetUploadRecordStatusRequest` | `BoolResponse` | 重置上传记录状态 |
| `UpdateUploadRecordClassification` | `UpdateUploadRecordClassificationRequest` | `UpdateClassificationResponse` | 更新上传记录分类 |
| `MarkUploadRecordAsReturned` | `MarkUploadRecordAsReturnedRequest` | `BoolResponse` | 标记上传记录为退回 |
| `DeleteUploadRecordAfterReview` | `DeleteUploadRecordAfterReviewRequest` | `BoolResponse` | 审核后删除上传记录 |
| `RotateUploadImage` | `RotateUploadImageRequest` | `BoolResponse` | 旋转上传图片 |
| `GetAvailableClassifications` | `Empty` | `AvailableClassificationsResponse` | 获取可用分类选项 |

**服务 2**: `StudentManagementGrpcService` - 学生管理服务

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `CreateStudent` | `CreateStudentRequest` | `StudentDto` | 创建学生 |
| `GetStudent` | `GetStudentRequest` | `StudentDto` | 获取学生信息 |
| `UpdateStudent` | `UpdateStudentRequest` | `BoolResponse` | 更新学生信息 |
| `DeleteStudent` | `DeleteStudentRequest` | `BoolResponse` | 删除学生 |
| `ListStudents` | `ListStudentsRequest` | `PagedStudentResponse` | 学生列表 |
| `GetIdentityAccountsByStudentId` | `GetAccountsByStudentIdRequest` | `AccountListResponse` | 获取学生关联的身份账户 |
| `LinkIdentityAccountToStudent` | `LinkAccountRequest` | `BoolResponse` | 关联身份账户到学生 |
| `UnlinkIdentityAccountFromStudent` | `UnlinkAccountRequest` | `BoolResponse` | 解除身份账户关联 |
| `GetStudentsByIdentityAccountId` | `GetStudentsByAccountIdRequest` | `StudentListResponse` | 获取身份账户关联的学生 |
| `SetDefaultStudent` | `SetDefaultStudentRequest` | `BoolResponse` | 设置默认学生 |
| `GetStudentOpenSubjects` | `GetStudentOpenSubjectsRequest` | `OpenSubjectsResponse` | 获取学生开放科目 |
| `SetStudentOpenSubjects` | `SetOpenSubjectsRequest` | `BoolResponse` | 设置学生开放科目 |
| `GetAvailableSubjects` | `Empty` | `AvailableSubjectsResponse` | 获取可用科目 |
| `ListOssObjects` | `ListOssObjectsRequest` | `ListOssObjectsResponse` | 列出 OSS 对象 |
| `GetRegisteredOssPaths` | `Empty` | `GetRegisteredOssPathsResponse` | 获取已注册 OSS 路径 |
| `DeleteOssObject` | `DeleteOssObjectRequest` | `BoolResponse` | 删除 OSS 对象 |
| `MoveOssObject` | `MoveOssObjectRequest` | `MoveOssObjectResponse` | 移动 OSS 对象 |
| `GetAllUploadRecords` | `GetAllUploadRecordsRequest` | `UploadRecordsPageResult` | 获取所有上传记录 |

**核心枚举**:
- `Grade`: 年级 (小学1-6, 初中1-3, 高中1-3)
- `Subject`: 科目 (语文、数学、英语、物理、化学、生物、历史、地理、政治)
- `UploadStatus`: 上传状态 (待处理、处理中、已完成、失败、已退回)
- `CheckInItemType`: 签到项目类型 (拼写、释义、背诵)

### 3.3 Mistake (错题管理)

**包名**: `ruoyu.study.mistake.v1`

**服务**: `MistakeGrpcService`

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `SubmitMistakeUpload` | `SubmitMistakeUploadRequest` | `SubmitMistakeUploadResponse` | 提交错题上传 |
| `GetMistakeItem` | `IdRequest` | `MistakeItemDto` | 获取错题条目 |
| `GetMistakeItemsByUpload` | `GetMistakeItemsByUploadRequest` | `MistakeItemListResponse` | 获取上传的错题条目 |
| `GetMistakeItemList` | `GetMistakeItemListRequest` | `MistakeItemPageResult` | 获取错题列表 |
| `GetPendingReviewUploads` | `GetPendingReviewUploadsRequest` | `PendingReviewUploadListResponse` | 获取待审核上传 |
| `ReviewMistakeItem` | `ReviewMistakeItemRequest` | `BoolResponse` | 审核错题条目 |
| `AddMistakeItem` | `AddMistakeItemRequest` | `MistakeItemDto` | 添加错题条目 |
| `UpdateMistakeItem` | `UpdateMistakeItemRequest` | `MistakeItemDto` | 更新错题条目 |
| `DeleteMistakeItem` | `IdRequest` | `BoolResponse` | 删除错题条目 |
| `CompleteUploadReview` | `CompleteUploadReviewRequest` | `CompleteUploadReviewResponse` | 完成上传审核 |
| `AddMistakePractice` | `AddMistakePracticeRequest` | `MistakePracticeDto` | 添加错题练习 |
| `GetMistakePractices` | `IdRequest` | `MistakePracticeListResponse` | 获取错题练习 |
| `AnalyzeMistakeType` | `AnalyzeMistakeRequest` | `MistakeTypeResponse` | 分析错题类型 |
| `LogMistakeProcess` | `LogMistakeProcessRequest` | `BoolResponse` | 记录错题处理日志 |
| `GetMistakeProcessHistory` | `IdRequest` | `ProcessLogListResponse` | 获取错题处理历史 |
| `GetAllReferencedImagePaths` | `Empty` | `GetAllReferencedImagePathsResponse` | 获取所有引用的图片路径 |

### 3.4 Homework (作业管理)

**包名**: `ruoyu.study.homework.v1`

**服务**: `HomeworkGrpcService`

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `CreateHomework` | `CreateHomeworkRequest` | `CreateHomeworkResponse` | 创建作业 |
| `GetHomework` | `GetHomeworkRequest` | `GetHomeworkResponse` | 获取作业 |
| `GetHomeworkList` | `GetHomeworkListRequest` | `HomeworkPageResult` | 获取作业列表 |
| `UpdateHomework` | `UpdateHomeworkRequest` | `BoolResponse` | 更新作业 |
| `DeleteHomework` | `IdRequest` | `BoolResponse` | 删除作业 |
| `SubmitHomework` | `SubmitHomeworkRequest` | `BoolResponse` | 提交作业 |
| `ReviewHomework` | `ReviewHomeworkRequest` | `BoolResponse` | 审核作业 |
| `LogHomeworkProcess` | `LogHomeworkProcessRequest` | `BoolResponse` | 记录作业处理日志 |
| `GetHomeworkProcessHistory` | `IdRequest` | `ProcessLogListResponse` | 获取作业处理历史 |

**核心枚举**:
- `HomeworkStatus`: 作业状态

### 3.5 QuestionBank (题库)

**包名**: `ruoyu.study.questionbank.v1`

**服务**: `QuestionBankGrpcService`

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `GetQuestion` | `GetQuestionRequest` | `QuestionDto` | 获取题目 |
| `SearchQuestions` | `SearchQuestionsRequest` | `QuestionPageResult` | 搜索题目 |
| `AddOrUpdateQuestion` | `AddOrUpdateQuestionRequest` | `BoolResponse` | 添加或更新题目 |
| `DeleteQuestion` | `IdRequest` | `BoolResponse` | 删除题目 |
| `GetQuestions` | `GetQuestionsRequest` | `QuestionDtoList` | 获取题目列表 |
| `GetKnowledge` | `IdRequest` | `KnowledgeDto` | 获取知识点 |
| `GetAllKnowledges` | `GetAllKnowledgesRequest` | `KnowledgeDtoList` | 获取所有知识点 |
| `AddOrUpdateKnowledge` | `AddOrUpdateKnowledgeRequest` | `BoolResponse` | 添加或更新知识点 |
| `DeleteKnowledge` | `IdRequest` | `BoolResponse` | 删除知识点 |
| `GetKnowledgesByGradeAndSubject` | `GetKnowledgesByGradeAndSubjectRequest` | `KnowledgeDtoList` | 按年级和科目获取知识点 |
| `GetKnowledgeByNameLike` | `GetKnowledgeByNameLikeRequest` | `KnowledgeDtoList` | 按名称模糊搜索知识点 |
| `GetAllKnowledgesWithPaging` | `GetAllKnowledgesWithPagingRequest` | `KnowledgePageResult` | 分页获取所有知识点 |
| `BatchTagKnowledge` | `BatchTagKnowledgeRequest` | `BoolResponse` | 批量标记知识点 |
| `GetQuestionKnowledges` | `GetQuestionKnowledgesRequest` | `QuestionKnowledgeDtoList` | 获取题目的知识点 |
| `GetQuestionsByKnowledge` | `GetQuestionsByKnowledgeRequest` | `QuestionPageResult` | 按知识点获取题目 |
| `RemoveAllQuestionKnowledges` | `RemoveAllQuestionKnowledgesRequest` | `BoolResponse` | 移除题目的所有知识点 |

### 3.6 Vocabulary (词汇)

**包名**: `ruoyu.study.vocabulary.v1`

**服务**: `VocabularyGrpcService`

| 方法 | 请求类型 | 响应类型 | 说明 |
|------|----------|----------|------|
| `Get` | `GetDetailRequest` | `VocabularyDto` | 获取单个词汇 |
| `Search` | `SearchRequest` | `VocabularyPageResult` | 搜索词汇 |
| `AddOrUpdate` | `AddOrUpdateRequest` | `BoolResponse` | 添加或更新词汇 |
| `GetQuestion` | `GetQuestionRequest` | `QuestionResponse` | 获取词汇测试题 |

---

## 4. 统一错误响应规范

详细规范请参考 [error-handling.md](./error-handling.md)。

### 4.1 REST API 错误响应格式

```json
{
  "success": false,
  "message": "人类可读的错误描述",
  "errorCode": "MACHINE_READABLE_CODE",
  "details": {}
}
```

### 4.2 HTTP 状态码映射

| 状态码 | 说明 | 使用场景 |
|--------|------|----------|
| 200 | 成功 | 请求成功处理 |
| 400 | 请求无效 | 参数验证失败、格式错误 |
| 401 | 未认证 | 未提供或无效的认证凭据 |
| 403 | 禁止访问 | 已认证但无权限 |
| 404 | 资源不存在 | 请求的资源未找到 |
| 409 | 冲突 | 资源状态冲突 |
| 422 | 无法处理 | 业务规则验证失败 |
| 429 | 请求过多 | 频率限制 |
| 500 | 服务器内部错误 | 未预期的服务端异常 |
| 502 | 网关错误 | 下游 gRPC 服务不可用 |

### 4.3 gRPC 状态码映射

| gRPC StatusCode | HTTP Status Code | 说明 |
|-----------------|------------------|------|
| `InvalidArgument` | 400 | 参数验证失败 |
| `Unauthenticated` | 401 | 认证失败 |
| `PermissionDenied` | 403 | 权限不足 |
| `NotFound` | 404 | 资源不存在 |
| `AlreadyExists` | 409 | 资源已存在 |
| `FailedPrecondition` | 422 | 业务前置条件不满足 |
| `ResourceExhausted` | 429 | 资源耗尽/限流 |
| `Internal` | 500 | 服务内部错误 |
| `Unavailable` | 502 | 服务不可用 |

### 4.4 通用错误代码

| 错误代码 | HTTP 状态码 | 说明 |
|----------|-------------|------|
| `INVALID_ARGUMENT` | 400 | 请求参数无效 |
| `VALIDATION_FAILED` | 400 | 请求验证失败 |
| `UNAUTHORIZED` | 401 | 未认证 |
| `TOKEN_EXPIRED` | 401 | Token 已过期 |
| `FORBIDDEN` | 403 | 无权限访问 |
| `NOT_FOUND` | 404 | 资源不存在 |
| `CONFLICT` | 409 | 资源冲突 |
| `SERVICE_UNAVAILABLE` | 502 | 下游服务不可用 |
| `INTERNAL_ERROR` | 500 | 服务器内部错误 |

---

## 5. 关键接口示例

### 5.1 User Portal 示例

#### 5.1.1 上传图片

**请求**:
```http
POST /api/user/upload/images
Content-Type: multipart/form-data
Authorization: Bearer {token}

{
  "studentId": "guid",
  "images": [binary],
  "comments": "数学错题"
}
```

**响应**:
```json
{
  "success": true,
  "data": {
    "id": "guid",
    "studentId": "guid",
    "status": "PENDING",
    "imagePaths": ["path1", "path2"],
    "comments": "数学错题",
    "createdAt": "2024-01-01T00:00:00Z"
  }
}
```

#### 5.1.2 获取上传记录列表

**请求**:
```http
GET /api/user/upload/records?studentId={guid}&status=PENDING&page=1&pageSize=20
Authorization: Bearer {token}
```

**响应**:
```json
{
  "success": true,
  "data": [...],
  "total": 100,
  "page": 1,
  "pageSize": 20,
  "totalPages": 5
}
```

### 5.2 Teacher Portal 示例

#### 5.2.1 获取待审核上传列表

**请求**:
```http
GET /api/teacher/mistake/pending-review?page=1&pageSize=20&subjects=2,3
Authorization: Bearer {token}
```

**响应**:
```json
{
  "success": true,
  "data": [
    {
      "uploadId": "guid",
      "studentId": "guid",
      "studentName": "张三",
      "subject": 2,
      "grade": 7,
      "imagePaths": [...],
      "createdAt": "2024-01-01T00:00:00Z"
    }
  ],
  "total": 50,
  "page": 1,
  "pageSize": 20
}
```

#### 5.2.2 审核错题条目

**请求**:
```http
POST /api/teacher/mistake/review
Authorization: Bearer {token}
Content-Type: application/json

{
  "mistakeItemId": "guid",
  "reviewStatus": "APPROVED",
  "reviewComment": "正确",
  "grade": 7
}
```

**响应**:
```json
{
  "success": true,
  "message": "审核成功"
}
```

### 5.3 Admin Portal 示例

#### 5.3.1 获取学生列表

**请求**:
```http
GET /api/admin/students?name=张&grade=7&page=1&pageSize=20
Authorization: Bearer {token}
```

**响应**:
```json
{
  "success": true,
  "data": [
    {
      "id": "guid",
      "name": "张三",
      "grade": 7,
      "identityAccountIds": ["guid1", "guid2"],
      "createdAt": 1234567890,
      "updatedAt": 1234567890
    }
  ],
  "total": 100,
  "page": 1,
  "pageSize": 20
}
```

#### 5.3.2 创建学生

**请求**:
```http
POST /api/admin/students
Authorization: Bearer {token}
Content-Type: application/json

{
  "name": "李四",
  "grade": 8,
  "identityAccountIds": ["guid"]
}
```

**响应**:
```json
{
  "success": true,
  "data": {
    "id": "guid",
    "name": "李四",
    "grade": 8,
    "identityAccountIds": ["guid"],
    "createdAt": 1234567890,
    "updatedAt": 1234567890
  }
}
```

#### 5.3.3 关联身份账户到学生

**请求**:
```http
POST /api/admin/students/{studentId}/accounts
Authorization: Bearer {token}
Content-Type: application/json

{
  "identityAccountId": "guid"
}
```

**响应**:
```json
{
  "success": true,
  "message": "Identity account linked to student successfully."
}
```

#### 5.3.4 获取年级选项

**请求**:
```http
GET /api/admin/students/grades
Authorization: Bearer {token}
```

**响应**:
```json
{
  "success": true,
  "data": [
    {"value": 1, "label": "小学一年级"},
    {"value": 2, "label": "小学二年级"},
    ...
  ]
}
```

---

## 附录

### A. 科目代码对照表

| 代码 | 科目 |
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

### B. 年级代码对照表

| 代码 | 年级 |
|------|------|
| 1 | 小学一年级 |
| 2 | 小学二年级 |
| 3 | 小学三年级 |
| 4 | 小学四年级 |
| 5 | 小学五年级 |
| 6 | 小学六年级 |
| 7 | 初中一年级 |
| 8 | 初中二年级 |
| 9 | 初中三年级 |
| 10 | 高中一年级 |
| 11 | 高中二年级 |
| 12 | 高中三年级 |
