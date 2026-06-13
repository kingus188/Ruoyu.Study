# 错题列表 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # MistakeList
backend/Database/TeacherDbService.cs      # GetSubjectsByUserId
```

## 关键接口签名

```csharp
[HttpGet("list")]
Task<IActionResult> MistakeList(CancellationToken cancellationToken)
```

## 数据流

```
GET /api/mistake/list?studentId=xxx&subject=2,4
  ├─ TeacherDbService.GetSubjectsByUserId → 教师科目
  ├─ MistakeGrpcService.GetMistakeItemListAsync(studentId, reviewStatus=Confirmed)
  ├─ 内存过滤：teacherSubjects.Contains(item.Subject)
  ├─ 内存过滤：selectedSubjects（如有）
  └─ 内存分页
```

## 依赖的外部服务

- Mistake Service: GetMistakeItemList
- 数据库: teacher_subjects（教师科目）
