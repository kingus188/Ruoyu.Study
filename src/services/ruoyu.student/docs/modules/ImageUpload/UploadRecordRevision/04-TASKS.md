# UploadRecordRevision — 任务清单 (TASKS)

> 说明：本功能代码已实现完成，下列任务为 **代码评审与自动化验证** 任务。

```json
[
  {
    "id": "REVIEW-01",
    "depends_on": [],
    "action": "评审 ImageUploadRecordModel.cs 字段与数据模型：确认 ImagePaths/ImageRotations/Status/Version/UpdatedAt 的命名、默认值与文档语义与 SPEC 一致；确认 StudentId 与 FK 约束一致。",
    "files": ["src/Domain/Models/ImageUploadRecordModel.cs"],
    "acceptance": "代码阅读签名与注释一致；编译通过 dotnet build。",
    "notes": "模型字段必须与 ImageUploadRecordRepository 中的映射保持严格一致。"
  },
  {
    "id": "REVIEW-02",
    "depends_on": [],
    "action": "评审 IImageUploadRecordRepository.cs 仓储接口：确认所有必需的 CRUD 与查询方法存在（Add/GetById/GetByIdAndStudentId/GetList/Delete/Update/GetExpiredRecords/GetByStatus）。",
    "files": ["src/Domain/Repositories/IImageUploadRecordRepository.cs"],
    "acceptance": "dotnet build；接口与 ImageUploadRecordRepository 实现一一对应。",
    "notes": "任何缺失方法都必须在实现中补齐或在评审结论中明确标注风险。"
  },
  {
    "id": "REVIEW-03",
    "depends_on": [],
    "action": "评审 ImageUploadRecordRepository.cs 仓储实现：确认 ImagePaths/ImageRotations 字段的 JSON 序列化/反序列化对合法、非法、空字符串、null、单元素 JSON、数组均有正确的兼容性处理；确认 Update 时 version 自增逻辑正确。",
    "files": ["src/Database/Repositories/ImageUploadRecordRepository.cs"],
    "acceptance": "编译通过；代码走查 ParseImagePaths/ParseImagePaths 返回行为符合 SPEC。",
    "notes": "脏数据兼容逻辑不得抛出异常，应静默回退为安全值。"
  },
  {
    "id": "TEST-01",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行退回状态与备注测试：非 Processing 状态调用 MarkUploadRecordAsReturnedAsync 返回 true 且 Status=Returned 且 Comments 一致；Processing 状态调用返回 false。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.MarkUploadRecordAsReturnedAsync",
    "notes": "Comments 字段支持中文。"
  },
  {
    "id": "TEST-02",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行图片移除与记录自动删除测试：移除最后一张图片应触发 RecordDeleted=true 且记录不可再查询；移除非最后一张应保留记录且 RemainingImageCount 正确减少。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.RemoveImageFromRecordAsync",
    "notes": "索引越界必须被拒绝。"
  },
  {
    "id": "TEST-03",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行追加图片测试：AppendImagesToRecordAsync 追加图片后 ImagePaths.Count 增加且状态重置为 Pending，并触发 Enqueue。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.AppendImagesToRecordAsync",
    "notes": "追加后必须重入分析队列。"
  },
  {
    "id": "TEST-04",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行审核后删除测试：有图片时返回 false 且保留记录；无图片或记录不存在返回 true。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.DeleteUploadRecordAfterReviewAsync",
    "notes": "必须与 RemoveImagesFromRecordAsync 集成验证。"
  },
  {
    "id": "TEST-05",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行旋转图片测试：90/180/270 度成功；0 度成功但无实际写入；45 度或非法角度返回 false；越界索引返回 false；错误 studentId 返回 false。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.RotateUploadImageAsync",
    "notes": "旋转必须同时更新指纹。"
  },
  {
    "id": "TEST-06",
    "depends_on": ["REVIEW-01", "REVIEW-02", "REVIEW-03"],
    "action": "执行 CreateReturnedRecordAsync 退回记录创建测试：使用已存在的 OSS 路径创建 Returned 状态记录，断言 Success=true 且 Status=Returned 且指纹写入。",
    "files": ["test/Services/ImageUploadDomainServiceTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~ImageUploadDomainServiceTests.CreateReturnedRecordAsync",
    "notes": "该方法不得删除传入 imagePaths 对应的 OSS 文件。"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02", "TEST-03", "TEST-04", "TEST-05", "TEST-06"],
    "action": "在 Release 配置下编译解决方案并运行所有测试，打印覆盖率摘要。",
    "files": ["src/services/ruoyu.student/*.sln", "src/services/ruoyu.student/src/**/*.cs", "src/services/ruoyu.student/test/**/*.cs"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~ImageUpload",
    "notes": "必须零警告，无测试失败。"
  }
]
```
