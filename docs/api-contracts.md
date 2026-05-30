# API 契约总览

本文档是 API 契约的总索引，详细文档请参考各项目：

## 目录
- [REST API 总览](#rest-api-总览)
- [gRPC API 总览](#grpc-api-总览)
- [项目文档索引](#项目文档索引)

---

## REST API 总览

| 服务 | 路径前缀 | 详细文档 |
|------|---------|---------|
| User Portal | `/api/user/*` | [user_portal/docs/api.md](../user_portal/docs/api.md) |
| Teacher Portal | `/api/teacher/*` | [teacher_portal/docs/api.md](../teacher_portal/docs/api.md) |
| Admin Portal | `/api/admin/*` | [admin_portal/docs/api.md](../admin_portal/docs/api.md) |
| Identity | `/api/*` | [backend/QuantumZhou.Identity/docs/BusinessRequirements.md](../backend/QuantumZhou.Identity/docs/BusinessRequirements.md) |

---

## gRPC API 总览

| 服务 | 包名 | Proto 文件 |
|------|------|-----------|
| Identity | `quantumzhou.identity.v1` | [auth.proto](../backend/QuantumZhou.Identity/backend/Contract/Protos/auth.proto) |
| Student | `ruoyu.student.v1` | [student.proto](../backend/ruoyu.student/src/Contract/Protos/student.proto) |
| Mistake | `ruoyu.mistake.v1` | [mistake.proto](../backend/ruoyu.mistake/src/Contract/Protos/mistake.proto) |
| Homework | `ruoyu.homework.v1` | [homework.proto](../backend/ruoyu.homework/src/Contract/Protos/homework.proto) |
| QuestionBank | `ruoyu.questionbank.v1` | [questionbank.proto](../backend/ruoyu.questionBank/src/Contract/Protos/questionbank.proto) |
| Vocabulary | `ruoyu.vocabulary.v1` | [vocabulary.proto](../backend/ruoyu.vocabulary/src/Contract/Protos/vocabulary.proto) |

---

## 项目文档索引

| 项目 | 文档位置 |
|------|---------|
| User Portal API | [user_portal/docs/api.md](../user_portal/docs/api.md) |
| Teacher Portal API | [teacher_portal/docs/api.md](../teacher_portal/docs/api.md) |
| Admin Portal API | [admin_portal/docs/api.md](../admin_portal/docs/api.md) |
| 统一错误响应 | [error-handling.md](./error-handling.md) |

---

## 技术栈

- **REST API**: ASP.NET Core Web API
- **gRPC**: .NET gRPC
- **身份认证**: JWT Token
