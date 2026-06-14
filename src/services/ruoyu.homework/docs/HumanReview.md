# HumanReview — ruoyu.homework

> 代码审查发现项，按优先级排列。已解决项必须移除。

## P0 — 必须修复

（无）

## P1 — 应尽快修复

| ID | 问题 | 位置 | 状态 | 批复 |
|----|------|------|------|------|
| HR-01 | 中文异常消息 | HomeworkServiceImpl.cs, HomeworkDomainService.cs | 待修复 | |
| HR-02 | 单文件包含多个类型 | HomeworkModel.cs, HomeworkDomainService.cs | 待修复 | |
| HR-03 | Guid.Parse 无 try-catch | 多处 | 待修复 | |
| HR-04 | UpdateHomework Subject > 0 条件阻止设为 0 | HomeworkDomainService.cs | 待修复 | |
| HR-05 | GetHomework 授权检查不完整 | HomeworkServiceImpl.cs | 待修复 | |
