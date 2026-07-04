# 错题列表 — 设计说明 (DESIGN)

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

## 文件结构

```
backend/Controllers/MistakeController.cs   # MistakeList
backend/Database/TeacherDbService.cs      # GetSubjectsByUserId
frontend/src/components/RecordList.vue    # 错题本前端组件
frontend/src/composables/useAuth.ts       # 认证与科目状态管理
```

## 关键接口签名

```csharp
[HttpGet("list")]
Task<IActionResult> MistakeList(CancellationToken cancellationToken)
```

## 数据流

```
GET /api/mistake/list?studentId=xxx&subject=2&page=1&pageSize=20
  ├─ TeacherDbService.GetSubjectsByUserId → 教师科目
  ├─ 解析 subject 参数（单选）
  ├─ MistakeGrpcService.GetMistakeItemListAsync(studentId, subject, page, size, reviewStatus=Confirmed)
  ├─ 内存过滤：teacherSubjects.Contains(item.Subject)
  └─ 返回分页结果（使用 gRPC 原生分页）
```

## 依赖的外部服务

- Mistake Service: GetMistakeItemList
- 数据库: teacher_subjects（教师科目）

## 前端设计

### 科目选择

- 单选模式：跨学科老师只需要选择某个学科查询
- 默认选择教师的第一个科目
- 只在教师有多个科目时显示科目选择器

### 分页

- 默认每页 20 条
- 支持 10/20/50 条每页选项
- 使用 gRPC 原生分页，效率更高
