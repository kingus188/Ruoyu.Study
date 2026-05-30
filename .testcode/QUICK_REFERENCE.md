# 🚀 测试快速参考

## ⚡ 一键完整测试流程

```bash
# 1. 启动服务
cd /Users/phil/Code/git/Ruoyu.Study
./.testcode/start-all.sh

# 2. 等待服务启动
sleep 30

# 3. 验证服务
curl -s http://localhost:5002/health > /dev/null && echo "✅ 服务已就绪" || echo "❌ 服务启动失败"

# 4. 运行E2E测试
./.testcode/run_test1.sh

# 5. 运行单元测试
./scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration

# 6. 停止服务
cd .testcode && kill $(cat pid_*) 2>/dev/null || true
```

---

## 📋 测试账号速查

| 角色 | 手机/用户名 | 密码/验证码 | 登录地址 |
|------|------------|------------|----------|
| 🔑 管理员 | `admin` | `Admin@2026` | http://localhost:5002 |
| 👨‍🎓 学生 | `13800001111` | `666666` | http://localhost:5003 |
| 👨‍🏫 教师 | `13800002222` | `666666` | http://localhost:5004 |

**⚠️ 测试验证码固定为: `666666`**

---

## 🔧 服务端口速查

```
Mock S3:        8333
Identity gRPC:  5001
Identity HTTP:  5002
User Portal:    5003
Teacher Portal: 5004
Student:        5005
Mistake gRPC:   5006
Mistake HTTP:   5007
Admin Portal:   5020
```

---

## 📊 测试统计

- **单元测试:** 277个 (必须全部通过)
- **E2E测试:** 12步 (完整业务流程)
- **测试覆盖:** 核心业务逻辑 100%

---

## ❌ 常见错误修复

### 服务启动失败
```bash
# 强制停止
pkill -9 -f "dotnet run"
cd .testcode && kill $(cat pid_*) 2>/dev/null || true

# 重新启动
./start-all.sh
```

### 测试数据问题
```bash
# 重新设置测试数据
python3 setup_test_data.py
```

### 日志查看
```bash
# 实时查看所有日志
tail -f logs/*.log

# 查看特定服务
tail -f logs/identity.log
```

---

## ✅ 提交前检查清单

- [ ] 单元测试全部通过 (277/277)
- [ ] E2E测试通过 (如修改核心流程)
- [ ] 服务正常运行
- [ ] 无编译警告
