# gRPC 服务说明文档

## 服务架构

本项目包含以下 gRPC 服务：

### 1. StudentLearningGrpcService（学生学习服务）
**端口**: 50051

**职责**: 管理学生个人学习数据

**主要功能**:
- 学生档案管理（创建、更新、查询）
- 个人词汇学习管理（导入、复习、进度统计）
- 打卡系统（每日打卡、连续天数统计、日历查看）
- 学习统计（总体进度、单词书统计）

**项目结构**:
```
Ruoyu.Study.Grpc.Student/
├── Ruoyu.Study.Student.Contract/      # Proto 定义
├── Ruoyu.Study.Student.Domain/        # 领域服务
├── Ruoyu.Study.Student.Infra.Database/# 数据库访问
├── Ruoyu.Study.Student.Service/       # gRPC 实现
└── Ruoyu.Study.Student.Host/          # 服务宿主
```

**数据库表**:
- `student_profile` - 学生档案表
- `student_vocabulary` - 学生词汇表
- `vocabulary_daily_stat` - 词汇每日统计表
- `check_in` - 打卡表
- `check_in_item` - 打卡项目表

---

### 2. MistakeAnalysisGrpcService（错题分析服务）
**端口**: 50052

**职责**: 错题分析、生词提取、教材关联

**主要功能**:
- 错题录入与管理（增删改查）
- 错题类型分析（马虎/知识点/文意）
- 生词提取（从错题文本提取）
- 教材知识关联（原句、知识点、用法）

**项目结构**:
```
Ruoyu.Study.Grpc.Mistake/
├── Ruoyu.Study.Mistake.Contract/      # Proto 定义
├── Ruoyu.Study.Mistake.Domain/        # 领域服务
├── Ruoyu.Study.Mistake.Infra.Database/# 数据库访问
├── Ruoyu.Study.Mistake.Service/       # gRPC 实现
└── Ruoyu.Study.Mistake.Host/          # 服务宿主
```

**数据库表**:
- `mistake` - 错题表
- `mistake_process_log` - 错题处理日志表
- `extracted_vocabulary` - 提取的生词表

---

### 3. 现有服务

#### LibraryGrpcService（题目库服务）
**职责**: 题目和知识点管理

#### VocabularyGrpcService（词汇服务）
**职责**: 公共词汇库管理

#### VocabularyBookGrpcService（单词本服务）
**职责**: 单词本管理

---

## 服务部署架构

```
┌─────────────────────────────────────────────────────────────┐
│                        客户端层                              │
│              (WinForms客户端 / Web管理后台)                   │
└─────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────┐
│                      WebApi 网关层                           │
│              (Ruoyu.Distribution.WebApi)                    │
└─────────────────────────────────────────────────────────────┘
                              │
        ┌─────────────────────┼─────────────────────┐
        ▼                     ▼                     ▼
┌───────────────┐    ┌─────────────────┐    ┌─────────────────┐
│   公共服务     │    │   学生个人服务   │    │   错题分析服务   │
│  (已有gRPC)   │    │  (新增gRPC)     │    │  (新增gRPC)     │
│               │    │                 │    │                 │
│ Library Svc   │    │ StudentLearning │    │ MistakeAnalysis │
│ Vocabulary Svc│    │    Port: 50051  │    │   Port: 50052   │
│ VocabBook Svc │    │                 │    │                 │
└───────────────┘    └─────────────────┘    └─────────────────┘
```

---

## 快速开始

### 1. 启动 StudentLearning 服务

```bash
cd Ruoyu.Study.Grpc.Student/Ruoyu.Study.Student.Host
dotnet run
```

服务将在 `http://localhost:50051` 启动

### 2. 启动 MistakeAnalysis 服务

```bash
cd Ruoyu.Study.Grpc.Mistake/Ruoyu.Study.Mistake.Host
dotnet run
```

服务将在 `http://localhost:50052` 启动

### 3. Docker 部署

```bash
# 构建 StudentLearning 服务镜像
cd Ruoyu.Study.Grpc.Student
docker build -t ruoyu-student-learning -f Ruoyu.Study.Student.Host/Dockerfile .

# 构建 MistakeAnalysis 服务镜像
cd Ruoyu.Study.Grpc.Mistake
docker build -t ruoyu-mistake-analysis -f Ruoyu.Study.Mistake.Host/Dockerfile .

# 运行容器
docker run -d -p 50051:50051 ruoyu-student-learning
docker run -d -p 50052:50052 ruoyu-mistake-analysis
```

---

## 数据库配置

### StudentLearning 服务数据库连接字符串

```json
{
  "ConnectionStrings": {
    "StudentDb": "Server=localhost;Database=ruoyu_study_student;Uid=root;Pwd=your_password;"
  }
}
```

### MistakeAnalysis 服务数据库连接字符串

```json
{
  "ConnectionStrings": {
    "MistakeDb": "Server=localhost;Database=ruoyu_study_mistake;Uid=root;Pwd=your_password;"
  }
}
```

---

## 开发计划

### 第一阶段 (MVP)

**StudentLearning 服务**:
- [x] 学生档案管理
- [x] 词汇学习管理
- [x] 打卡系统
- [ ] 学习统计完善

**MistakeAnalysis 服务**:
- [ ] 错题录入与管理
- [ ] 错题类型分析
- [ ] 生词提取（基础版）
- [ ] 教材知识关联

### 第二阶段

- AI 辅助生词提取
- 智能错题分析
- 学习路径推荐

---

## 注意事项

1. **数据库依赖**: 确保 MySQL 数据库已安装并运行
2. **端口冲突**: 确保 50051 和 50052 端口未被占用
3. **Proto 文件**: 修改 proto 文件后需要重新生成代码
4. **服务发现**: 生产环境建议使用 Consul 或 Kubernetes 服务发现

---

*文档版本: v1.0*
*更新日期: 2026-04-02*
