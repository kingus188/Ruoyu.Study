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

## 2. 错题上传与分析流程（VL 模型自动拆分 + 手动分配双轨）

### 业务约束

- 一次上传最多 **9 张图片**，所有图片归属同一条 `image_upload_record`。
- 上传记录**只承载图片路径**，不再承担 subject/grade/classification 字段。
- 系统在上传成功后**自动触发 VL 模型分析**（如未配置 VL Key，则跳过自动分析，等待管理员手动分配）。
- VL 模型分析后会按"是否属于同一道错题"将图片**拆分为 0..N 组**（每组 = 一道错题）。
- 管理员也可以**手动**在上传记录中挑选任意 1 张或几张图片，指定学科/年级创建为一道错题。

### 详细流程说明

1. 学生选择最多 9 张错题图片，分片上传到 staging 暂存区。
2. 系统计算每张图片的 SHA256 哈希值，重复图片直接拒绝。
3. staging 中的图片被移动到正式目录（`uploads/{studentId}/{yyyy}/{MM}/{dd}/{recordId}/upload_{i}.jpg`）。
4. 创建 `image_upload_record` 记录，状态为 `Completed`，并将 `recordId` 入分析队列。
5. **VL 模型自动分析阶段**（仅当 `VlAnalyzer.IsConfigured = true`）：
   - 拉取 record 的全部图片。
   - 调用 VL 模型识别每张图片的内容（学科、年级、错题类型）。
   - 按"同一道错题"的语义，将图片**拆分为多组**。例如：上传 3 张 → 拆分为 `[[0,1], [2]]` 表示图片 0、1 是同一道错题，图片 2 是另一道。
   - 对每一组，调用 Mistake 服务的 `SubmitMistakeUpload` 创建一条 `mistake_item`（初始 `PendingReview`）。
   - 如果 VL 分析失败或返回 0 组，则保持记录为 `Completed`，由管理员手动分配。
6. **管理员手动分配阶段**（始终可用，作为自动分配的兜底）：
   - 管理员在 Admin Portal 选择一个 `Completed` 状态的上传记录。
   - 选定其中若干张图片，指定 `subject`、`grade`、可选 `comments`。
   - 对每一组（一个 assignment），调用 Mistake 服务的 `SubmitMistakeUpload` 创建一条 `mistake_item`。
   - 同一上传记录可被分配多次（每次创建新的 mistake_item），互不影响。
7. 上传记录的 `image_paths` 字段在审核通过前**不会减少**，但可以与下游 mistake_item 形成 `source_upload_id` 关联。

```mermaid
sequenceDiagram
    autonumber
    participant S as 学生
    participant UP as 用户门户
    participant USAPI as Student gRPC
    participant OSS as 对象存储
    participant AW as UploadAnalysisWorker
    participant VL as VL 模型
    participant MAPI as Mistake gRPC
    participant MR as mistake_item 表
    participant AP as 管理员门户

    S->>UP: 上传错题图片(最多9张,分片)
    UP->>USAPI: UploadImagesByPaths
    activate USAPI
    USAPI->>USAPI: 计算SHA256 + 重复检测
    USAPI->>OSS: 移动 staging → uploads/{studentId}/...
    USAPI->>USAPI: 创建 image_upload_record (Status=Completed)
    USAPI-->>UP: 返回 recordId
    deactivate USAPI

    AW->>USAPI: 从队列获取 recordId
    AW->>USAPI: 标记为 Processing
    AW->>OSS: 读取全部图片
    AW->>VL: 分析图片内容 + 分组
    alt VL 可用且分析成功
        VL-->>AW: 返回 N 组 (groupIndex, [imageIndex])
        loop 每一组
            AW->>MAPI: SubmitMistakeUpload(studentId, subject, grade, imagePaths, sourceUploadId)
            MAPI->>MR: 创建一条 mistake_item (PendingReview)
        end
    else VL 未配置或失败
        AW->>USAPI: 保持 Completed,等待管理员手动分配
    end
    AW->>USAPI: 标记为 Completed

    AP->>USAPI: 拉取待分配上传记录
    AP->>AP: 管理员选择图片 + 学科/年级
    loop 每一个 assignment
        AP->>MAPI: SubmitMistakeUpload(...)
        MAPI->>MR: 创建一条 mistake_item (PendingReview)
    end
```

### 关键状态转换

```mermaid
stateDiagram-v2
    [*] --> Pending: 入队
    Pending --> Processing: Worker 取出
    Processing --> Completed: 分析完成 / VL未配置
    Processing --> Failed: 分析异常
    Completed --> Completed: 管理员追加分配(创建更多 mistake_item)
    Completed --> [*]: 所有图片经审核后从 image_paths 移除
```

> **重要**：`image_upload_record.Status` 进入 `Completed` 之后**不会回退**到 Pending/Processing（除非管理员显式 `reset-status`），因为分析是"增强"而非"必需"——管理员手动分配可以独立完成。

## 3. 教师审核错题流程（含上传记录自动清理）

### 详细流程说明

1. 教师通过 `/api/mistake/pending-reviews` 拉取待审核的 `mistake_item` 列表（按 `source_upload_id` 聚合展示）。
2. 教师对每条 `mistake_item` 单独审核：
   - 审核通过（`Confirmed`）：记录审核人、时间、意见。
   - 审核驳回（`Rejected`）：保留记录并写明意见。
3. 当某条 `mistake_item` 状态变为 `Confirmed`（`mistake_item.status` 实际在 `mistake_item.review_status` 字段）：
   - Mistake 服务**不立即迁移图片**——继续等待同 `source_upload_id` 的其他 `mistake_item` 审核。
4. 教师调用 `/api/mistake/complete-review` 完成该上传记录的整批审核（仅当 `source_upload_id` 下不存在 `PendingReview` 时可成功）：
   - 对每条 `Confirmed` 的 `mistake_item`：
     - 将其 `source_regions` 中 `uploads/` 前缀的图片**复制**到 `mistakes/` 前缀。
     - **从 `image_upload_record.image_paths` 中移除**该图片路径（通过 gRPC 调用 Student 服务的 `RemoveImagesFromRecord`）。
     - 更新 `mistake_item.source_regions` 中的 `sourceImagePath` 为新的 `mistakes/` 路径。
     - 删除 OSS 中的 `uploads/` 副本。
   - 对每条 `Rejected` 的 `mistake_item`：
     - 不复制图片，但同样从 `image_upload_record.image_paths` 中移除（避免无效图片长期堆积）。
5. Student 服务收到 `RemoveImagesFromRecord` 后：
   - 从 `image_upload_record.image_paths` 中剔除指定路径。
   - 删除 `image_fingerprint` 中对应记录。
   - 删除 OSS 中对应文件。
   - **如果 `image_paths` 清空，则删除整条 `image_upload_record`（连带其全部 fingerprint 记录）**。
6. 同一条 `mistake_item` 一旦被审核，无论结果如何，都不再依赖原始 `image_upload_record` 的存在（错题存储在 `mistake_item.source_regions`）。

```mermaid
sequenceDiagram
    autonumber
    participant T as 教师
    participant TP as Teacher Portal
    participant MAPI as Mistake gRPC
    participant MR as mistake_item 表
    participant SAPI as Student gRPC
    participant UR as image_upload_record 表
    participant OSS as 对象存储

    T->>TP: /api/mistake/pending-reviews
    TP->>MAPI: GetPendingReviewUploads
    MAPI-->>TP: 列出待审核 (按 source_upload_id 聚合)

    loop 每条 mistake_item
        T->>TP: /api/mistake/review-item (Confirmed/Rejected)
        TP->>MAPI: ReviewMistakeItem
        MAPI->>MR: 更新 review_status
    end

    T->>TP: /api/mistake/complete-review (sourceUploadId)
    TP->>MAPI: CompleteUploadReview
    activate MAPI
    MAPI->>MR: 校验不存在 PendingReview
    loop 每条 Confirmed item
        MAPI->>OSS: 复制 uploads/* → mistakes/*
        MAPI->>OSS: 删除 uploads/*
        MAPI->>MR: 更新 source_regions 为 mistakes/*
    end
    MAPI->>SAPI: RemoveImagesFromRecord(recordId, imagePaths)
    activate SAPI
    SAPI->>UR: 从 image_paths 移除
    SAPI->>UR: 删除 fingerprint 记录
    SAPI->>OSS: 删除 uploads/* 文件
    alt image_paths 清空
        SAPI->>UR: 删除整条 image_upload_record
    end
    SAPI-->>MAPI: 移除结果(recordDeleted, remainingImageCount)
    deactivate SAPI
    MAPI-->>TP: CompleteUploadReviewResponse
    deactivate MAPI
```

### 审核状态转换

```mermaid
stateDiagram-v2
    [*] --> PendingReview: 提交错题 (VL拆分 or 管理员分配)
    PendingReview --> Confirmed: 审核通过(图片待迁移)
    PendingReview --> Rejected: 审核驳回(图片待清理)
    Confirmed --> ImageMigrated: CompleteUploadReview后
    Rejected --> ImageCleaned: CompleteUploadReview后
```

### 上传记录生命周期

```mermaid
stateDiagram-v2
    [*] --> Active: 创建记录(image_paths 非空)
    Active --> PartiallyProcessed: 管理员分配/VL拆分创建 mistake_item
    PartiallyProcessed --> PartiallyProcessed: 继续分配其他图片
    PartiallyProcessed --> FullyProcessed: 全部图片被审核后从 image_paths 移除
    FullyProcessed --> [*]: 记录删除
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

### 管理员按图片粒度分配流程

管理员在上传记录管理页面，可以按图片粒度将上传记录中的图片分配到错题条目（多个 assignment → 多个 mistake_item）：

1. 查看待分配的上传记录（`status = Completed` 且 `image_paths` 非空）。
2. 选择需要分配的图片（支持多选，可跨多个 assignment）。
3. 为每个 assignment 内的图片指定学科、年级、可选备注。
4. 系统对每个 assignment 调用 `MistakeService.SubmitMistakeUpload` 创建一条 `mistake_item`（初始 `PendingReview`）。
5. 一个 assignment 内的所有图片**共享一个 `mistake_item`**（视为同一道错题的多张配图）。
6. 同一上传记录可被分配多次（每次创建新的 mistake_item），互不影响。
7. 上传记录**不删除**，由"教师审核 → RemoveImagesFromRecord"流程触发自然清理。

```mermaid
sequenceDiagram
    autonumber
    participant A as 管理员
    participant AP as 管理员门户
    participant USAPI as Student gRPC
    participant MAPI as Mistake gRPC
    participant MR as mistake_item 表

    A->>AP: 选择上传记录 + 选定图片子集(可多组)
    AP->>USAPI: GetUploadRecord
    USAPI-->>AP: 返回 record + image_paths
    loop 每个 assignment
        A->>AP: 填写 subject/grade/comments
        AP->>MAPI: SubmitMistakeUpload(studentId, subject, grade, imagePaths, sourceUploadId)
        MAPI->>MR: 创建一条 mistake_item (PendingReview)
        MAPI-->>AP: 返回 mistakeItemId
    end
    AP-->>A: 展示创建结果(每组一条)
```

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
| 1 | Pending | 待处理（Worker 队列中） |
| 2 | Processing | 处理中（Worker 正在调用 VL 分析） |
| 3 | Completed | 已完成（VL 分析完成 / VL 未配置 / 手动分配完成） |
| 4 | Failed | 失败（VL 分析异常） |
| 5 | Returned | 已退回（教师手动退回） |

### 上传记录与业务实体的关系

上传记录（`image_upload_record`）是**纯图片容器**，不携带学科/年级/分类字段。这些属性由下游业务实体携带：

| 业务实体 | 携带字段 | 与上传记录的关系 |
|----------|----------|----------------|
| `mistake_item` | subject, grade | 通过 `source_upload_id` 与一条上传记录关联；一条上传记录可对应 0..N 条 mistake_item |

**关键规则**：

- 一次上传的 1~9 张图片可被**任意拆分**到多个不同学科/不同 mistake_item 中。
- 拆分方式有两种：
  - **VL 模型自动拆分**：Worker 调用 VL 分析后按"是否同一道错题"将图片索引分组，每组创建一条 mistake_item。
  - **管理员手动分配**：管理员按图片粒度选择图片子集并指定学科/年级，每组创建一条 mistake_item。
- 一个 `mistake_item` 是**一道错题**，可包含 1~N 张图片（保存在 `mistake_item.source_regions` 中）。

### 上传记录完成判断

> **完成判断**：`image_upload_record.image_paths` 是否为空。
>
> - 创建时 `image_paths` 填充所有上传图片 → 记录处于"待处理"状态。
> - 教师审核完成后，`RemoveImagesFromRecord` 从 `image_paths` 移除被审核的图片。
> - 当 `image_paths` 数组为空时：
>   - 删除该 `image_upload_record` 整条记录（连带删除全部 `image_fingerprint`）。
>   - 同步删除 OSS 中所有相关 `uploads/` 文件。
>   - 不需要额外计数器或状态位。

### 错题审核状态

| 状态值 | 状态名 | 说明 |
|--------|--------|------|
| 0 | PendingReview | 待审核 |
| 1 | Confirmed | 已确认（图片待 `CompleteUploadReview` 时迁移） |
| 2 | Rejected | 已拒绝（图片待 `CompleteUploadReview` 时清理） |

## 8. 关键业务规则

1. **重复图片检测**：同一学生不能上传相同的图片（通过 SHA256 哈希值检测）。
2. **一次最多 9 张图片**：单次 `UploadImagesByPaths` 调用中 `stagingPaths.Count ≤ 9`；超出则被服务端拒绝。
3. **VL 自动拆分（可选）**：当 `VlAnalyzerOptions.IsConfigured = true` 时，`UploadAnalysisWorker` 会在上传完成后异步调用 VL 模型；若模型返回 N 个分组，则调用 N 次 `SubmitMistakeUpload`，每次创建一条 mistake_item。
4. **VL 不可用时的兜底**：VL Key 缺失或调用失败时，记录直接置为 `Completed`（不写入分组），由管理员通过 Admin Portal 手动分配。
5. **一组图片 = 一道错题**：VL 拆分或管理员手动分配时，一个 `mistake_item` 包含的 `source_regions` 数量等于该组内图片的数量。
6. **手动分配可多次**：同一上传记录可被分配任意次，每次生成新的 `mistake_item`，互不影响。
7. **审核通过触发图片迁移**：教师 `CompleteUploadReview` 后，`Confirmed` 的 `mistake_item` 中的图片被复制到 `mistakes/` 并从 `uploads/` 中删除。
8. **审核通过触发上传记录瘦身**：无论 `Confirmed` / `Rejected`，对应图片路径都会被从 `image_upload_record.image_paths` 中移除。
9. **空记录自动删除**：`RemoveImagesFromRecord` 后若 `image_paths` 清空，则整条 `image_upload_record` 记录被删除（连带全部 `image_fingerprint` 和 OSS 文件）。
10. **签到任务**：每次签到自动创建 3 个任务，全部完成才算签到完成。
11. **连续签到计算**：从当前日期向前推算，连续有签到记录的天数。
12. **按图片粒度分配**：管理员可以将同一上传记录中的不同图片分配到不同学科的 mistake_item；每个 mistake_item 独立携带 subject/grade。
