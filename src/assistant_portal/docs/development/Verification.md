# Verification — 验证清单

## 骨架阶段验证

- [x] 后端项目可编译：`dotnet build backend/AssistantPortal.sln -c Release`
- [x] 前端项目可构建：`cd frontend && npm run build`
- [x] 健康检查端点：`GET /health` 返回 200
- [x] 文档完整：docs/ 全套入口文档存在
- [x] PROJECT.md 已更新

## Auth 模块验证（待实现）

- [ ] SmsLogin 端点测试
- [ ] Callback 端点测试
- [ ] CheckAssistant 端点测试
- [ ] 互斥校验测试
- [ ] 集成测试：完整登录流程

## 业务模块验证（待实现）

- [ ] Mistake BFF 代理测试
- [ ] Document BFF 代理测试
- [ ] QuestionBank BFF 代理测试
