# 测试文档索引

## 📚 测试文档列表

### 1. [FULL_TEST_GUIDE.md](./FULL_TEST_GUIDE.md) - 完整测试指南 ⭐⭐⭐
**推荐程度：** ⭐⭐⭐ 必读

包含：
- 完整测试流程（从环境准备到测试执行）
- 所有测试账号和配置信息
- 服务启动和停止步骤
- E2E测试、单元测试详细说明
- 常见问题排查指南
- 提交前检查清单

### 2. [QUICK_REFERENCE.md](./QUICK_REFERENCE.md) - 快速参考 ⭐⭐
**推荐程度：** ⭐⭐ 日常使用

包含：
- 一键完整测试命令
- 测试账号速查表
- 服务端口速查表
- 常见错误修复
- 快速检查清单

### 3. [TEST_SETUP_GUIDE.md](./TEST_SETUP_GUIDE.md) - 测试环境搭建指南 ⭐⭐
**推荐程度：** ⭐⭐ 初次搭建

包含：
- Identity服务API调用说明
- 测试数据创建方法
- 各服务接口文档
- 日志查看方法

### 4. [e2e-test-*.md](./e2e-test-*.md) - E2E测试场景文档
各种E2E测试场景说明：
- e2e-test-manual-assignment.md - 手动指派错题
- e2e-test-mistake-rejection.md - 教师驳回调错题
- e2e-test-multi-image-mistake.md - 多图片错题
- e2e-test-multi-subject-teacher.md - 多学科教师

---

## 🎯 使用建议

### 新人入职
1. 先阅读 [FULL_TEST_GUIDE.md](./FULL_TEST_GUIDE.md) 了解完整测试流程
2. 阅读 [TEST_SETUP_GUIDE.md](./TEST_SETUP_GUIDE.md) 了解环境搭建
3. 尝试运行完整测试流程

### 日常开发
1. 查看 [QUICK_REFERENCE.md](./QUICK_REFERENCE.md) 获取快速命令
2. 运行单元测试：`./scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration`
3. 修改核心流程后运行E2E测试：`./.testcode/run_test1.sh`

### 问题排查
1. 查看 [FULL_TEST_GUIDE.md](./FULL_TEST_GUIDE.md) 第八章"常见问题排查"
2. 查看服务日志：`tail -f .testcode/logs/<service>.log`
3. 检查测试数据：`python3 setup_test_data.py`

---

## 📞 文档维护

如发现文档内容与实际流程不符，请：
1. 更新 [FULL_TEST_GUIDE.md](./FULL_TEST_GUIDE.md)
2. 同步更新 [QUICK_REFERENCE.md](./QUICK_REFERENCE.md)
3. 提交代码并运行测试验证

---

**最后更新：** 2026-05-30
