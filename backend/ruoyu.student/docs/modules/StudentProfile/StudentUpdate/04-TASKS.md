# StudentUpdate — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 StudentProfileDomainService.cs 中 UpdateAsync 方法：确认存在性检查、字段更新、UpdatedAt 刷新、用户关联替换逻辑与 SPEC 一致。",
    "files": ["src/Domain/Services/StudentProfileDomainService.cs"],
    "acceptance": "代码阅读签名与注释一致；编译通过 dotnet build。",
    "notes": "用户关联替换必须先删后增，且在同一事务中完成。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 StudentProfileEntity.cs 中 ConcurrencyCheck 标注：确认 UpdatedAt 字段标记了 [ConcurrencyCheck]，EF Core 能正确检测并发冲突。",
    "files": ["src/Database/Entities/StudentProfileEntity.cs"],
    "acceptance": "编译通过；ConcurrencyCheck 属性存在。",
    "notes": "ConcurrencyCheck 是乐观并发控制的核心机制。"
  },
  {
    "id": "REVIEW-03",
    "depends_on": [],
    "action": "评审 StudentManagementGrpcServiceImpl.cs 中 UpdateStudent 方法：确认参数校验逻辑（学生 ID GUID 格式、姓名非空、身份账户 ID GUID 格式校验）与 SPEC 一致。",
    "files": ["src/Service/StudentManagementGrpcServiceImpl.cs"],
    "acceptance": "编译通过；所有 InvalidArgument 场景均有覆盖。",
    "notes": "userIds 为空列表时不替换关联，仅当 Count > 0 时才替换。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行更新主流程测试：更新现有学生的姓名和年级，断言返回 true、Name 和 Grade 已更新、UpdatedAt 接近当前时间（±5s）。",
    "files": ["test/Services/StudentProfileDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~StudentProfileDomainServiceTests.UpdateAsync",
    "notes": "UpdatedAt 必须被刷新。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行学生不存在测试：对不存在的 ID 调用 UpdateAsync，断言返回 false。",
    "files": ["test/Services/StudentProfileDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UpdateAsync_WhenStudentNotFound",
    "notes": ""
  },
  {
    "id": "TEST-03",
    "depends_on": ["TEST-01"],
    "action": "执行用户关联替换测试：提供新的 userIds 列表，断言旧关联被删除、新关联被写入、数量正确。",
    "files": ["test/Services/StudentProfileDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UpdateAsync_WithUserIds",
    "notes": "DeleteByStudentIdAsync 和 AddRangeAsync 应在同一事务中调用。"
  },
  {
    "id": "TEST-04",
    "depends_on": ["TEST-01"],
    "action": "执行并发冲突测试：模拟 SaveChangesAsync 抛出 DbUpdateConcurrencyException，断言异常被正确传播。",
    "files": ["test/Services/StudentProfileDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UpdateAsync_ConcurrencyConflict",
    "notes": "并发冲突应由上层处理。"
  },
  {
    "id": "TEST-05",
    "depends_on": ["TEST-01"],
    "action": "执行 gRPC 参数校验测试：传入非法 GUID 格式的学生 ID、空姓名、非法身份账户 ID，断言均抛出 RpcException(StatusCode.InvalidArgument)。",
    "files": ["test/Services/StudentManagementGrpcServiceImplTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~UpdateStudent_InvalidArgument",
    "notes": ""
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03", "TEST-04", "TEST-05"],
    "action": "在 Release 配置下编译解决方案并运行所有测试，打印覆盖率摘要。",
    "files": ["backend/ruoyu.student/*.sln", "backend/ruoyu.student/src/**/*.cs", "backend/ruoyu.student/test/**/*.cs"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~StudentProfile",
    "notes": "必须零警告，无测试失败。"
  }
]
```
