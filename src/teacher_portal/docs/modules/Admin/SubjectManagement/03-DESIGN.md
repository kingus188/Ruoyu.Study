# 科目管理 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/AdminController.cs   # GetTeacherSubjects, SetTeacherSubjects, AddTeacherSubject, RemoveTeacherSubject, GetAvailableSubjects
backend/Database/TeacherDbService.cs    # GetSubjectsByUserId, SetSubjectsByUserId, AddSubjectByUserId, RemoveSubjectByUserId
```

## 关键接口签名

```csharp
[HttpGet("teachers/{userId}/subjects")] IActionResult GetTeacherSubjects(string userId)
[HttpPut("teachers/{userId}/subjects")] IActionResult SetTeacherSubjects(string userId, SetSubjectsRequest request)
[HttpPost("teachers/{userId}/subjects/{subject}")] IActionResult AddTeacherSubject(string userId, int subject)
[HttpDelete("teachers/{userId}/subjects/{subject}")] IActionResult RemoveTeacherSubject(string userId, int subject)
[HttpGet("available-subjects")] IActionResult GetAvailableSubjects()
```

## 依赖的数据库表

- [teacher_subjects](../../../database/tables/teacher_subjects.md)
