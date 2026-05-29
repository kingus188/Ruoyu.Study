# 业务流程文档

## 1. 核心业务流程概览

系统包含以下核心业务流程：

- **错题上传与分析**：学生上传错题图片，系统进行分析和分类
- **教师审核错题**：教师审核学生上传的错题，确保质量
- **学生练习错题**：学生使用已审核的错题进行练习
- **管理员操作**：管理员进行系统管理
- **签到流程**：学生日常签到，记录学习进度

```mermaid
graph TB
    A[学生用户] -->|上传错题| B[错题上传与分析流程]
    B --> C[错题审核流程]
    C -->|审核通过| D[学生练习错题流程]
    E[管理员] --> F[管理员操作流程]
    A --> G[签到流程]
    H[教师] --> C
```

## 2. 错题上传与分析流程

### 详细流程说明

1. 学生选择需要上传的错题图片
2. 系统进行重复图片检测（通过SHA256哈希值）
3. 上传图片到OSS存储
4. 创建上传记录并加入分析队列
5. 后台工作进程进行图片分析
6. 根据分析结果进行分类（错题/作业/未分类）
7. 如果分类为错题，自动提交到错题服务

```mermaid
sequenceDiagram
    autonumber
    participant S as 学生
    participant SAPI as 学生服务API
    participant OSS as 对象存储
    participant FPR as 指纹仓库
    participant UR as 上传记录仓库
    participant AQ as 分析队列
    participant AW as 分析工作进程
    participant MAPI as 错题服务API

    S->>SAPI: 上传错题图片
    activate SAPI
    
    SAPI->>SAPI: 计算图片SHA256哈希值
    SAPI->>FPR: 检查是否存在重复图片
    FPR-->>SAPI: 返回重复检测结果
    
    alt 存在重复图片
        SAPI-->>S: 返回重复图片提示
        deactivate SAPI
    else 无重复图片
        SAPI->>OSS: 上传图片到存储
        OSS-->>SAPI: 返回图片路径
        SAPI->>FPR: 保存图片指纹记录
        SAPI->>UR: 创建上传记录(Pending状态)
        SAPI->>AQ: 加入分析队列
        SAPI-->>S: 返回上传成功及记录ID
        deactivate SAPI
        
        AW->>AQ: 从队列获取任务
        AW->>UR: 标记为Processing状态
        AW->>AW: 执行图片分析
        alt 自动分类成功
            AW->>UR: 更新分类和状态
            alt 分类为"错题"
                AW->>MAPI: 提交错题记录
                MAPI-->>AW: 返回创建成功
            end
        else 需要手动分类
            AW->>UR: 保持未分类状态
        end
        AW->>UR: 标记为Completed状态
    end
```

### 关键状态转换

```mermaid
stateDiagram-v2
    [*] --> Pending: 上传成功
    Pending --> Processing: 开始分析
    Processing --> Completed: 分析完成
    Processing --> Failed: 分析失败
    Completed --> Returned: 退回修改
    Returned --> Pending: 重新提交
```

## 3. 教师审核错题流程

### 详细流程说明

1. 教师查看待审核错题列表
2. 选择具体错题进行审核
3. 审核错题内容，可以：
   - 确认通过
   - 拒绝并给出理由
4. 完成该批次所有错题审核后，进行总结算
5. 系统自动迁移图片到错题专用存储路径

```mermaid
sequenceDiagram
    autonumber
    participant T as 教师
    participant AAPI as 管理员门户API
    participant MAPI as 错题服务API
    participant OSS as 对象存储
    participant MR as 错题记录仓库
    participant UR as 上传记录仓库

    T->>AAPI: 获取待审核错题列表
    AAPI->>MAPI: 调用GetPendingReviewUploads
    MAPI->>MR: 查询待审核错题
    MR-->>MAPI: 返回错题列表
    MAPI-->>AAPI: 返回审核列表
    AAPI-->>T: 展示待审核列表

    T->>AAPI: 审核单个错题(通过/拒绝)
    AAPI->>MAPI: 调用ReviewMistakeItem
    MAPI->>MR: 更新错题审核状态
    MAPI->>MR: 记录审核人、时间、意见
    MR-->>MAPI: 保存成功
    MAPI-->>AAPI: 返回审核结果
    AAPI-->>T: 显示审核成功

    T->>AAPI: 完成该批次审核
    AAPI->>MAPI: 调用CompleteUploadReview
    MAPI->>MR: 检查所有错题是否审核完成
    
    loop 每张错题图片
        MAPI->>OSS: 复制图片到mistakes路径
        OSS-->>MAPI: 复制成功
        MAPI->>OSS: 删除原uploads路径图片
        MAPI->>MR: 更新图片路径
    end
    
    MAPI-->>AAPI: 返回完成结果
    AAPI-->>T: 显示批次审核完成
```

### 审核状态转换

```mermaid
stateDiagram-v2
    [*] --> PendingReview: 提交错题
    PendingReview --> Confirmed: 审核通过
    PendingReview --> Rejected: 审核拒绝
```

## 4. 学生练习错题流程

### 详细流程说明

1. 学生查看自己的错题列表（按学科/年级筛选）
2. 选择具体错题进行练习
3. 记录练习结果（正确/错误）
4. 添加练习备注或上传解答图片
5. 查看练习历史记录

```mermaid
sequenceDiagram
    autonumber
    participant S as 学生
    participant SAPI as 学生服务API
    participant MAPI as 错题服务API
    participant MR as 错题记录仓库
    participant PR as 练习记录仓库

    S->>SAPI: 获取错题列表
    SAPI->>MAPI: 调用GetMistakeItemList
    MAPI->>MR: 查询学生错题
    MR-->>MAPI: 返回错题列表
    MAPI-->>SAPI: 返回结果
    SAPI-->>S: 展示错题列表

    S->>SAPI: 获取错题详情
    SAPI->>MAPI: 调用GetMistakeItem
    MAPI->>MR: 查询错题详情
    MR-->>MAPI: 返回详情
    MAPI-->>SAPI: 返回结果
    SAPI-->>S: 展示错题详情

    S->>SAPI: 提交练习记录(答案/是否正确/备注)
    SAPI->>MAPI: 调用AddMistakePractice
    MAPI->>PR: 创建练习记录
    PR-->>MAPI: 保存成功
    MAPI-->>SAPI: 返回练习记录
    SAPI-->>S: 显示练习记录

    S->>SAPI: 查看练习历史
    SAPI->>MAPI: 调用GetMistakePractices
    MAPI->>PR: 查询练习历史
    PR-->>MAPI: 返回历史记录
    MAPI-->>SAPI: 返回结果
    SAPI-->>S: 展示练习历史
```

## 5. 管理员操作流程

### 详细流程说明

管理员功能包括：
- 管理学生账户
- 查看所有错题记录
- 管理OSS审核记录
- 查看上传记录统计

```mermaid
sequenceDiagram
    autonumber
    participant A as 管理员
    participant AAPI as 管理员门户API
    participant IAPI as 身份服务API
    participant MAPI as 错题服务API
    participant SAPI as 学生服务API

    A->>AAPI: 登录系统
    AAPI->>IAPI: 验证管理员身份
    IAPI-->>AAPI: 返回认证结果
    AAPI-->>A: 登录成功

    A->>AAPI: 查询学生列表
    AAPI->>SAPI: 调用学生管理API
    SAPI-->>AAPI: 返回学生列表
    AAPI-->>A: 展示学生列表

    A->>AAPI: 查看所有错题
    AAPI->>MAPI: 调用GetMistakeItemList
    MAPI-->>AAPI: 返回错题列表
    AAPI-->>A: 展示错题记录

    A->>AAPI: 编辑错题信息
    AAPI->>MAPI: 调用UpdateMistakeItem
    MAPI-->>AAPI: 更新成功
    AAPI-->>A: 显示更新成功
```

## 6. 签到流程

### 详细流程说明

签到系统用于记录学生的每日学习活动：
1. 学生创建每日签到记录
2. 系统自动创建三个签到任务（拼写/释义/背诵）
3. 学生逐个完成签到任务
4. 所有任务完成后，当日签到标记为完成
5. 系统统计连续签到天数和总签到次数

```mermaid
sequenceDiagram
    autonumber
    participant S as 学生
    participant SAPI as 学生服务API
    participant CR as 签到记录仓库
    participant CIR as 签到项目仓库

    S->>SAPI: 创建签到(可选日期)
    activate SAPI
    SAPI->>CR: 检查当日是否已签到
    alt 已签到
        CR-->>SAPI: 返回已有签到
        SAPI-->>S: 返回已有签到记录
    else 未签到
        SAPI->>CR: 创建签到记录
        SAPI->>CIR: 创建3个签到项目
        note right of CIR: 拼写/释义/背诵
        CIR-->>SAPI: 创建成功
        SAPI-->>S: 返回签到记录
    end
    deactivate SAPI

    S->>SAPI: 完成签到项目
    activate SAPI
    SAPI->>CIR: 标记项目完成
    SAPI->>CIR: 检查是否所有项目完成
    alt 全部完成
        SAPI->>CR: 标记签到完成
    end
    SAPI-->>S: 返回完成结果
    deactivate SAPI

    S->>SAPI: 获取签到统计
    activate SAPI
    SAPI->>CR: 查询签到历史
    SAPI->>SAPI: 计算连续签到天数
    SAPI->>SAPI: 计算最长连续签到
    SAPI-->>S: 返回统计数据
    deactivate SAPI

    S->>SAPI: 获取签到日历
    activate SAPI
    SAPI->>CR: 查询某月签到记录
    SAPI->>CIR: 查询各日完成项目数
    SAPI-->>S: 返回日历数据
    deactivate SAPI
```

### 签到状态转换

```mermaid
stateDiagram-v2
    [*] --> Created: 创建签到
    Created --> InProgress: 开始任务
    InProgress --> Completed: 所有任务完成
```

## 7. 相关数据模型

### 上传记录状态

| 状态值 | 状态名 | 说明 |
|--------|--------|------|
| 1 | Pending | 待处理 |
| 2 | Processing | 处理中 |
| 3 | Completed | 已完成 |
| 4 | Failed | 失败 |
| 5 | Returned | 已退回 |

### 上传分类

| 分类值 | 分类名 | 说明 |
|--------|--------|------|
| 0 | Unknown | 未分类 |
| 1 | Mistake | 错题 |
| 2 | Homework | 作业 |

### 错题审核状态

| 状态值 | 状态名 | 说明 |
|--------|--------|------|
| 0 | PendingReview | 待审核 |
| 1 | Confirmed | 已确认 |
| 2 | Rejected | 已拒绝 |

## 8. 关键业务规则

1. **重复图片检测**：同一学生不能上传相同的图片（通过SHA256哈希值检测）
2. **图片迁移**：错题审核完成后，图片从`uploads/`路径迁移到`mistakes/`路径
3. **删除限制**：已关联错题的上传记录不能删除
4. **签到任务**：每次签到自动创建3个任务，全部完成才算签到完成
5. **连续签到计算**：从当前日期向前推算，连续有签到记录的天数
