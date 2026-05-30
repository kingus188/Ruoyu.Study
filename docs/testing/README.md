# 测试文档入口

本文档是 Ruoyu.Study 项目所有测试的统一入口。

## 目录

- [文档导航](#文档导航)
- [快速开始](#快速开始)
- [测试项目列表](#测试项目列表)
- [CI/CD 状态](#cicd-状态)

## 文档导航

### 测试相关文档
- [端到端测试说明](../../../.testcode/e2e-test-manual-assignment.md)
- [端到端测试-错题功能](../../../.testcode/e2e-test-mistake-rejection.md)
- [端到端测试-多图错题](../../../.testcode/e2e-test-multi-image-mistake.md)
- [端到端测试-多学科教师](../../../.testcode/e2e-test-multi-subject-teacher.md)
- [端到端测试-上传错题](../../../.testcode/e2e-test-upload-to-mistake.md)

### 项目特定文档
- [Identity 服务文档](../../backend/QuantumZhou.Identity/README.md)
- [错题服务文档](../../backend/ruoyu.mistake/README.md)
- [题库服务文档](../../backend/ruoyu.questionBank/README.md)
- [管理门户文档](../../admin_portal/docs/api.md)

## 快速开始

### 运行单元测试

#### .NET 项目测试
```bash
# 运行所有测试
cd /Users/phil/Code/git/Ruoyu.Study
dotnet test

# 运行特定项目测试
cd backend/QuantumZhou.Identity
dotnet test

# 运行特定测试类
dotnet test --filter "FullyQualifiedName~AuditServiceTests"
```

#### 前端测试
```bash
# 管理门户前端
cd admin_portal/frontend
npm install
npm test
```

### 运行端到端测试

#### 启动测试基础设施
```bash
cd /Users/phil/Code/git/Ruoyu.Study/.testcode
./start-all.sh
```

#### 运行测试脚本
```bash
# Python 测试脚本
python3 run_test1.sh
python3 run_test2.py
python3 run-multi-subject-test.py
```

## 测试项目列表

| 项目 | 路径 | 测试类型 | 状态 |
|------|------|----------|------|
| Identity 服务 | backend/QuantumZhou.Identity/test/ | 单元测试、集成测试 | ✅ |
| Common 库 | backend/ruoyu.common/test/ | 单元测试 | ✅ |
| 错题服务 | backend/ruoyu.mistake/test/ | 单元测试 | ✅ |
| 题库服务 | backend/ruoyu.questionBank/test/ | 单元测试 | ✅ |
| 学生服务 | backend/ruoyu.student/test/ | 单元测试 | ✅ |
| 管理门户 API | admin_portal/test/ | 单元测试 | ✅ |
| E2E 测试 | .testcode/ | 端到端测试 | 🔄 |

## CI/CD 状态

待配置 CI/CD 系统后，将在此显示实时构建和测试状态。
