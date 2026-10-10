# Verification — 验证清单

## 骨架阶段验证

- [x] 后端项目可编译：`dotnet build backend/AssistantPortal.sln -c Release`
- [x] 前端项目可构建：`cd frontend && npm run build`
- [x] 健康检查端点：`GET /health` 返回 200
- [x] 文档完整：docs/ 全套入口文档存在
- [x] PROJECT.md 已更新

## Auth 模块验证

测试位置、可执行命令和覆盖策略见 [助教认证](../modules/Auth/Authentication.md#验证)。真实 SignaCore 账户和部署后的完整联测需要对应环境与管理员配置，本地模拟测试不代表部署验证。

## 业务模块验证（待实现）

- [ ] Mistake BFF 代理测试
- [ ] Document BFF 代理测试
- [ ] Quaestura BFF 代理测试
