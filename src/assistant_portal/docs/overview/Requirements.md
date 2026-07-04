# Requirements — 需求清单

## 功能需求

### Auth 模块

| ID | 需求 | 优先级 | 状态 |
|----|------|--------|------|
| REQ-AUTH-01 | 短信验证码登录 | P0 | 待实现 |
| REQ-AUTH-02 | Token 刷新 | P0 | 待实现 |
| REQ-AUTH-03 | 获取当前用户信息 | P0 | 待实现 |
| REQ-AUTH-04 | Identity 回调端点（返回 `["assistant"]`） | P0 | 待实现 |
| REQ-AUTH-05 | 远程查询是否助教（X-Admin-Key 鉴权） | P0 | 待实现 |
| REQ-AUTH-06 | 助教-教师身份互斥校验 | P0 | 待实现 |

### Mistake 模块

| ID | 需求 | 优先级 | 状态 |
|----|------|--------|------|
| REQ-MIS-01 | 上传错题（代学生上传） | P1 | 待实现 |
| REQ-MIS-02 | 审核错题 | P1 | 待实现 |
| REQ-MIS-03 | 错题列表与详情查询 | P1 | 待实现 |

### Document 模块

| ID | 需求 | 优先级 | 状态 |
|----|------|--------|------|
| REQ-DOC-01 | 上传文档到 DocLibrary | P1 | 待实现 |
| REQ-DOC-02 | 查询文档解析状态 | P1 | 待实现 |

### QuestionBank 模块

| ID | 需求 | 优先级 | 状态 |
|----|------|--------|------|
| REQ-QB-01 | 题目管理（增删改查） | P2 | 待实现 |
| REQ-QB-02 | 标签管理 | P2 | 待实现 |

## 非功能需求

| ID | 需求 | 目标 |
|----|------|------|
| NFR-01 | 并发 | 助教用户量小，单实例足够 |
| NFR-02 | 可用性 | 与 Teacher Portal 一致 |
| NFR-03 | 安全 | JWT Bearer + AppSecret 网关校验 |
| NFR-04 | 可观测 | Serilog + Loki（与 Teacher Portal 一致） |

## 范围外

- 应用层权限细分（如某些助教只能审核错题，不能上传文档）
- 助教-教师身份兼任
- 助教与学科绑定（不维护 `assistant_subjects` 表）
