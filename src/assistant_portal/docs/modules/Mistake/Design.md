# Mistake BFF 共享库设计

## 背景

assistant_portal 需要实现：
1. 与学生相同的错题上传（复用 user_portal 的 ImageController + UploadRecordController）
2. 与教师相同的错题审核（复用 teacher_portal 的 MistakeController 的 ReviewItem 等）
3. 与教师相同的错题查看（复用 teacher_portal 的 MistakeController 的 List/Get 等）

为避免代码重复，抽两个共享库：

| 共享库 | 内容 | 引用方 |
|--------|------|--------|
| `Ruoyu.Study.MistakeReviewBff.Shared` | 教师端 MistakeController（重构为 ISubjectResolver） | teacher_portal, assistant_portal |
| `Ruoyu.Study.MistakeUploadBff.Shared` | 学生端 ImageController + UploadRecordController | user_portal, assistant_portal |

## 拆分两个库的原因

user_portal 不能引用教师端 MistakeController（路由 `/api/mistake` 与学生端 MistakeController 冲突）。拆分后 user_portal 只引用 UploadBff.Shared，不会被教师端 Controller 污染。

## ISubjectResolver 接口

教师端 MistakeController 的 `GetTeacherSubjects()` 强耦合 `TeacherDbService`。重构为接口：

```csharp
public interface ISubjectResolver
{
    List<int> GetSubjectIds(ClaimsPrincipal user);
}
```

| 实现 | 位置 | 行为 |
|------|------|------|
| `TeacherSubjectResolver` | teacher_portal | 查 `teacher_subjects` 表，返回教师授权科目 |
| `AssistantSubjectResolver` | assistant_portal | 查 `assistant_subjects` 表，返回助教授权科目（与教师一致） |

## 共享库项目结构

```
src/services/ruoyu.common/src/
├── Ruoyu.Study.Common/                    # 现有共享库
├── Ruoyu.Study.MistakeBff.GrpcClients/    # 新建：gRPC Client 生成（避免两个 BFF 共享库重复生成 Client 导致 CS0433）
│   └── Ruoyu.Study.MistakeBff.GrpcClients.csproj  # 引用 mistake.proto + mistake.common.proto + student.proto (GrpcServices="Client")
├── Ruoyu.Study.MistakeReviewBff.Shared/   # 新建
│   ├── Ruoyu.Study.MistakeReviewBff.Shared.csproj  # 引用 GrpcClients，不再直接引用 proto
│   ├── ISubjectResolver.cs
│   ├── MistakeReviewController.cs         # 从 teacher_portal 移入
│   └── Models/                             # Mistake 相关 DTO
└── Ruoyu.Study.MistakeUploadBff.Shared/   # 新建
    ├── Ruoyu.Study.MistakeUploadBff.Shared.csproj  # 引用 GrpcClients，不再直接引用 proto
    ├── ImageController.cs                  # 从 user_portal 移入
    ├── UploadRecordController.cs           # 从 user_portal 移入
    └── Models/                             # 上传相关 DTO
```

### 为什么需要 GrpcClients 项目

`MistakeReviewBff.Shared` 和 `MistakeUploadBff.Shared` 各自引用 `mistake.proto` + `student.proto` 生成 gRPC Client，导致 `assistant_portal` 同时引用两个共享库时 `StudentLearningGrpcService` / `MistakeGrpcService` 类型在两个程序集中重复定义（CS0433）。抽出一个独立的 `Ruoyu.Study.MistakeBff.GrpcClients` 项目集中生成 Client，两个共享库都引用它，避免类型冲突。

## 引用关系

| Portal | 引用共享库 | 自有 Controller |
|--------|-----------|----------------|
| teacher_portal | MistakeReviewBff.Shared + MistakeUploadBff.Shared（可选） | AuthController, TeacherController 等 |
| user_portal | MistakeUploadBff.Shared | MistakeController（学生端 list/get/delete）, AuthController |
| assistant_portal | MistakeReviewBff.Shared + MistakeUploadBff.Shared | AuthController（待实现） |

## UT 策略

- 共享库的 UT 在共享库自己的 Tests 项目中（覆盖核心逻辑）
- teacher_portal / user_portal 现有 UT 适配：从 mock gRPC Client 改为 mock ISubjectResolver（仅 teacher_portal 的 MistakeController UT）
- assistant_portal 不写引用代码的 UT（用户要求"引用代码就不用 UT 覆盖了"）

## 文档策略

- assistant_portal 的 `docs/modules/Mistake/` 记录"复用共享库 + 助教通过 assistant_subjects 表绑定学科"
- teacher_portal / user_portal 的现有文档更新"代码已移到共享库"
- 共享库本身不放文档（代码即事实）
