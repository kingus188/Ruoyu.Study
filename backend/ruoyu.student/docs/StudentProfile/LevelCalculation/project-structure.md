# 学生等级计算 - 项目结构文档

## 1. 代码结构

```
backend/ruoyu.student/
└── Domain/
    └── Services/
        └── StudentProfileDomainService.cs  # CalculateLevelAsync
```

## 2. 等级映射

| 分数范围 | 等级 | 枚举 |
|----------|------|------|
| < 90 | 低 | LOW |
| 90-119 | 中 | MEDIUM |
| ≥ 120 | 高 | HIGH |
