# 完整测试指南

## ⚠️ 重要说明

本文档记录了完整的测试流程，包含服务启动、测试数据准备、运行测试的每一个步骤。
**所有测试必须按照本文档执行，不允许跳过任何步骤！**

---

## 一、测试环境准备

### 1.1 必需软件

- .NET 8 SDK (已验证版本: 8.0.125)
- Python 3
- PostgreSQL (可选，使用SQLite也可)
- Mock S3 Server (内置)

### 1.2 目录结构

```
Ruoyu.Study/
├── .testcode/                 # 测试相关文件
│   ├── start-all.sh          # 启动所有服务
│   ├── run_test1.sh          # E2E测试1: 手动指派错题
│   ├── run_test2.py          # E2E测试2: 教师驳回调错题
│   ├── setup_test_data.sh    # Shell版测试数据设置
│   ├── setup_test_data.py    # Python版测试数据设置
│   ├── TEST_SETUP_GUIDE.md   # 测试搭建指南
│   ├── logs/                 # 日志目录
│   └── src/                  # 测试基础设施
├── scripts/
│   ├── pre-commit.sh         # 提交前检查脚本
│   └── docker-check.sh       # Dockerfile检查工具
└── docs/
    └── docker-best-practices.md  # Docker最佳实践
```

---

## 二、服务启动

### 2.1 一键启动所有服务

**执行命令：**
```bash
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/start-all.sh
```

**预期输出：**
```
=== 启动所有服务 ===
1. 启动 MockS3Server...
MockS3Server 已启动 (PID: xxxxx)
2. 启动 Identity 服务...
Identity 服务已启动 (PID: xxxxx)
3. 启动 Student 服务...
Student 服务已启动 (PID: xxxxx)
4. 启动 Mistake 服务...
Mistake 服务已启动 (PID: xxxxx)
5. 启动 UserPortal 服务...
UserPortal 服务已启动 (PID: xxxxx)
6. 启动 TeacherPortal 服务...
TeacherPortal 服务已启动 (PID: xxxxx)
7. 启动 AdminPortal 服务...
AdminPortal 服务已启动 (PID: xxxxx)

=== 所有服务已启动！ ===
```

### 2.2 服务端口列表

| 服务 | 端口 | 说明 | 健康检查 |
|------|------|------|----------|
| Mock S3 | 8333 | 模拟S3对象存储 | `curl http://localhost:8333` |
| Identity (gRPC) | 5001 | 身份认证服务 | `curl http://localhost:5001/health` |
| Identity (HTTP) | 5002 | 身份认证管理端 | `curl http://localhost:5002/health` |
| Student | 5005 | 学生服务 | `curl http://localhost:5005` |
| Mistake (gRPC) | 5006 | 错题服务 | `curl http://localhost:5006/health` |
| Mistake (HTTP) | 5007 | 错题管理端 | `curl http://localhost:5007/health` |
| User Portal | 5003 | 用户门户 | `curl http://localhost:5003` |
| Teacher Portal | 5004 | 教师门户 | `curl http://localhost:5004` |
| Admin Portal | 5020 | 管理门户 | `curl http://localhost:5020` |

### 2.3 验证服务状态

**执行命令：**
```bash
echo "检查服务状态..." && \
curl -s http://localhost:8333 > /dev/null && echo "✅ MockS3" || echo "❌ MockS3" && \
curl -s http://localhost:5002/health > /dev/null && echo "✅ Identity" || echo "❌ Identity" && \
curl -s http://localhost:5005 > /dev/null && echo "✅ Student" || echo "❌ Student" && \
curl -s http://localhost:5003 > /dev/null && echo "✅ UserPortal" || echo "❌ UserPortal" && \
curl -s http://localhost:5004 > /dev/null && echo "✅ TeacherPortal" || echo "❌ TeacherPortal" && \
curl -s http://localhost:5020 > /dev/null && echo "✅ AdminPortal" || echo "❌ AdminPortal"
```

**预期输出：**
```
检查服务状态...
✅ MockS3
✅ Identity
✅ Student
✅ UserPortal
✅ TeacherPortal
✅ AdminPortal
```

### 2.4 停止所有服务

**执行命令：**
```bash
cd /Users/phil/Code/git/Ruoyu.Study/.testcode
kill $(cat pid_*) 2>/dev/null || true
```

---

## 三、测试数据准备

### 3.1 自动设置测试数据（推荐）

**执行命令：**
```bash
cd /Users/phil/Code/git/Ruoyu.Study
python3 .testcode/setup_test_data.py
```

或者使用Shell版本：
```bash
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/setup_test_data.sh
```

### 3.2 手动设置测试数据

#### 步骤1: 管理员登录

```bash
# 登录获取cookie
curl -X POST http://localhost:5002/api/admin/session/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"Admin@2026"}' \
  -c /tmp/admin_cookie.txt
```

#### 步骤2: 创建学生用户

```bash
curl -X POST http://localhost:5002/api/admin/users/phone \
  -H "Content-Type: application/json" \
  -b /tmp/admin_cookie.txt \
  -d '{
    "phone": "13800001111",
    "displayName": "测试学生",
    "nickname": "学生用户",
    "remark": "E2E测试学生账号"
  }'
```

#### 步骤3: 创建教师用户

```bash
curl -X POST http://localhost:5002/api/admin/users/phone \
  -H "Content-Type: application/json" \
  -b /tmp/admin_cookie.txt \
  -d '{
    "phone": "13800002222",
    "displayName": "测试教师",
    "nickname": "教师用户",
    "remark": "E2E测试教师账号"
  }'
```

#### 步骤4: 注册教师到教师门户

```bash
# 先登录获取token
curl -X POST http://localhost:5004/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800002222","code":"666666"}'
```

然后使用admin key注册教师：
```bash
curl -X POST http://localhost:5004/api/admin/teachers/by-user \
  -H "Content-Type: application/json" \
  -H "X-Admin-Key: test-admin-key-2026" \
  -d '{
    "userId": "<教师用户ID>",
    "phone": "13800002222",
    "subjects": [3],
    "username": "测试教师"
  }'
```

---

## 四、测试账号信息

### 4.1 预置账号

| 角色 | 登录方式 | 用户名/手机 | 密码/验证码 | 用途 |
|------|---------|------------|------------|------|
| 管理员 | 用户名密码 | `admin` | `Admin@2026` | 管理端登录、创建用户 |
| 学生 | 手机验证码 | `13800001111` | `666666` | E2E测试-学生端 |
| 教师 | 手机验证码 | `13800002222` | `666666` | E2E测试-教师端 |

### 4.2 验证码说明

**重要：** 测试环境中，短信验证码固定为 `666666`，无需实际发送短信。

发送验证码：
```bash
curl -X POST http://localhost:5003/api/auth/send-sms \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111"}'
```

使用验证码登录：
```bash
curl -X POST http://localhost:5003/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111","code":"666666"}'
```

---

## 五、运行测试

### 5.1 E2E测试 - 手动指派错题流程

**执行时机：** 每次修改核心业务流程后必须运行

**执行命令：**
```bash
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/run_test1.sh
```

**测试流程：**
1. ✅ 数据清理
2. ✅ Admin登录获取用户信息
3. ✅ 创建学生实体并关联账号
4. ✅ 注册教师
5. ✅ 学生和教师登录
6. ✅ 学生上传图片到OSS
7. ✅ 验证上传记录
8. ✅ 管理员手动分配为错题
9. ✅ 教师审核错题
10. ✅ 验证图片迁移 (uploads → mistakes)
11. ✅ 验证学生端错题列表
12. ✅ 验证上传记录锁定

**预期输出：**
```
=== 测试完成！===
✅ 所有主要步骤执行成功
```

**失败检查点：**
- 如果"学生登录失败" → 检查Identity服务是否正常运行
- 如果"上传失败" → 检查Mock S3服务是否正常运行
- 如果"管理员分配失败" → 检查AdminPortal服务是否正常运行

### 5.2 单元测试

**执行时机：** 每次代码修改后必须运行

**执行命令：**
```bash
cd /Users/phil/Code/git/Ruoyu.Study
./scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

**测试范围：**
- Admin.WebApi.Tests: 11个测试
- QuantumZhou.Identity.Tests: 127个测试
- Ruoyu.Study.Common.Tests: 35个测试
- Ruoyu.Study.Mistake.Domain.Tests: 16个测试
- QuestionBank.Test: 35个测试
- Ruoyu.Study.Vocabulary.Domain.Tests: 20个测试
- Ruoyu.Study.Homework.Domain.Tests: 22个测试
- TeacherWebApi.Tests: 11个测试

**总计：277个单元测试**

**预期输出：**
```
✅ 阶段 2 完成: 所有测试通过

==========================================
✅ PRE-COMMIT CHECK PASSED
==========================================

所有检查已通过！可以安全提交代码了。
```

### 5.3 完整测试流程（推荐）

**执行时机：** 重要版本发布前、大规模重构后

**执行步骤：**

```bash
# 1. 启动所有服务
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/start-all.sh

# 2. 等待服务启动（30秒）
sleep 30

# 3. 验证服务状态
echo "检查服务状态..." && \
curl -s http://localhost:8333 > /dev/null && echo "✅ MockS3" || echo "❌ MockS3" && \
curl -s http://localhost:5002/health > /dev/null && echo "✅ Identity" || echo "❌ Identity" && \
curl -s http://localhost:5005 > /dev/null && echo "✅ Student" || echo "❌ Student" && \
curl -s http://localhost:5003 > /dev/null && echo "✅ UserPortal" || echo "❌ UserPortal" && \
curl -s http://localhost:5004 > /dev/null && echo "✅ TeacherPortal" || echo "❌ TeacherPortal" && \
curl -s http://localhost:5020 > /dev/null && echo "✅ AdminPortal" || echo "❌ AdminPortal"

# 4. 运行E2E测试
./.testcode/run_test1.sh

# 5. 运行单元测试
./scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# 6. 停止所有服务
cd .testcode && kill $(cat pid_*) 2>/dev/null || true

# 7. 查看测试日志
ls -la logs/
```

---

## 六、集成测试（可选）

### 6.1 Identity集成测试

**注意：** 需要Docker支持（Testcontainers.PostgreSql）

```bash
dotnet test backend/QuantumZhou.Identity/QuantumZhou.Identity.IntegrationTests/QuantumZhou.Identity.IntegrationTests.csproj \
  --configuration Release --verbosity minimal
```

**如果Docker不可用：** 跳过此测试，使用E2E测试验证。

### 6.2 User Portal集成测试

**注意：** 需要所有服务正常运行

```bash
dotnet test user_portal/test/WebApi.Tests/WebApi.Tests.csproj \
  --configuration Release --verbosity minimal
```

---

## 七、日志查看

### 7.1 服务日志位置

```
.testcode/logs/
├── identity.log          # Identity服务日志
├── mock_s3.log          # Mock S3服务日志
├── student.log          # Student服务日志
├── mistake.log          # Mistake服务日志
├── user_portal.log      # User Portal日志
├── teacher_portal.log   # Teacher Portal日志
├── admin_portal.log     # Admin Portal日志
├── e2e_test1.log        # E2E测试1日志
├── e2e_test2.log        # E2E测试2日志
└── user_portal_integration_test.log  # User Portal集成测试日志
```

### 7.2 实时查看日志

```bash
# 查看Identity服务日志
tail -f .testcode/logs/identity.log

# 查看所有日志
tail -f .testcode/logs/*.log
```

---

## 八、常见问题排查

### 问题1: 服务启动失败

**症状：** start-all.sh执行后部分服务未启动

**排查步骤：**
```bash
# 1. 检查端口占用
lsof -i :5001
lsof -i :5002
lsof -i :5003
lsof -i :5004
lsof -i :5005

# 2. 查看服务日志
tail -50 .testcode/logs/<service>.log

# 3. 清理残留进程
cd .testcode && kill $(cat pid_*) 2>/dev/null || true
pkill -f "dotnet run"

# 4. 重新启动
./.testcode/start-all.sh
```

### 问题2: E2E测试失败

**症状：** run_test1.sh执行后出现错误

**排查步骤：**
```bash
# 1. 确认所有服务运行正常
echo "检查服务状态..." && curl -s http://localhost:5002/health > /dev/null && echo "✅ Identity" || echo "❌ Identity"

# 2. 检查测试数据
curl -X GET "http://localhost:5002/api/admin/users?phone=13800001111" \
  -b /tmp/admin_cookie.txt

# 3. 查看详细日志
cat .testcode/logs/e2e_test1.log

# 4. 检查数据库
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT * FROM mistake_item LIMIT 5;"
```

### 问题3: 单元测试失败

**症状：** pre-commit.sh执行后有测试失败

**排查步骤：**
```bash
# 1. 运行单个项目测试查看详细错误
dotnet test admin_portal/test/Admin.WebApi.Tests/Admin.WebApi.Tests.csproj \
  --configuration Release --verbosity normal

# 2. 查看测试输出
dotnet test --list-tests

# 3. 运行特定测试
dotnet test --filter "FullyQualifiedName~TestName"
```

### 问题4: 验证码登录失败

**症状：** 学生/教师登录返回401或500

**解决方案：**
1. 确认使用固定验证码 `666666`
2. 检查手机号是否已注册
3. 检查Identity服务日志

```bash
# 重新发送验证码
curl -X POST http://localhost:5003/api/auth/send-sms \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111"}'

# 使用验证码登录
curl -X POST http://localhost:5003/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111","code":"666666"}'
```

### 问题5: 图片上传失败

**症状：** OSS返回错误或图片未保存

**排查步骤：**
```bash
# 1. 检查Mock S3服务
curl http://localhost:8333

# 2. 检查上传目录
curl "http://localhost:8333/ruoyu-study?prefix=uploads/"

# 3. 查看S3日志
tail -50 .testcode/logs/mock_s3.log
```

---

## 九、测试数据清理

### 9.1 数据库清理

```bash
# 清理Mistake数据库
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "DELETE FROM process_log; DELETE FROM mistake_practice; DELETE FROM mistake_item;"

# 清理Student数据库
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "DELETE FROM image_fingerprint; DELETE FROM image_upload_record; DELETE FROM student_profile;"

# 清理OSS
curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
keys = [k.find('Key').text for k in root.findall('Contents') if k.find('Key') is not None]
for key in keys:
    print(key)
" | while read key; do
    curl -s -X DELETE "http://localhost:8333/ruoyu-study/$key" > /dev/null
done
```

### 9.2 清理残留进程

```bash
# 强制停止所有服务
cd /Users/phil/Code/git/Ruoyu.Study/.testcode
kill -9 $(cat pid_* 2>/dev/null) 2>/dev/null || true
pkill -9 -f "dotnet run" 2>/dev/null || true
rm -f pid_*
```

---

## 十、提交前检查清单

每次提交代码前，确保以下检查通过：

- [ ] `scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration` 执行成功
- [ ] 所有277个单元测试通过
- [ ] 如果修改了核心流程，运行 `./.testcode/run_test1.sh` E2E测试
- [ ] 代码编译无警告
- [ ] 无未提交的修改（除了必要的测试数据）

---

## 十一、联系方式

如遇到测试相关问题，请检查：
1. 服务日志：`.testcode/logs/`
2. 测试指南：`.testcode/TEST_SETUP_GUIDE.md`
3. Docker最佳实践：`docs/docker-best-practices.md`

---

**文档版本：** 1.0
**最后更新：** 2026-05-30
**维护者：** 测试团队
