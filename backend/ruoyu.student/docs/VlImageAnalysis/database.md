# VL 图片分析 - 数据库设计文档

## 1. 概述

VL图片分析模块负责自动分析学生上传的图片，识别学科、年级，并进行分组。该模块依赖其他模块的数据表，不维护独立的数据表。

## 2. 依赖的数据表

| 数据表 | 用途 |
|--------|------|
| image_upload_record | 存储待分析的上传记录 |
| image_fingerprint | 关联分析结果与图片 |

## 3. 分析结果存储

### 3.1 上传记录状态变化

VL分析过程中，image_upload_record.status 的变化：

| 状态 | 说明 | 说明 |
|------|------|------|
| 1 | PENDING | 待分析 |
| 2 | PROCESSING | 分析中 |
| 3 | COMPLETED | 分析完成 |
| 4 | FAILED | 分析失败 |
| 5 | RETURNED | 已退回 |

### 3.2 分析结果分发

分析完成后，结果通过gRPC调用Mistake服务创建错题记录：

```
Student服务                          Mistake服务
┌─────────────────┐                ┌──────────────────────┐
│ UploadAnalysis   │                │ MistakeGrpcService   │
│ Worker           │                │                      │
│       │          │   gRPC         │  SubmitMistakeUpload │
│       ▼          │ ──────────────►│                      │
│   VL模型分析     │                │                      │
│       │          │   gRPC         │  SubmitMistakeUpload │
│       ▼          │ ──────────────►│  (多次调用，按分组)  │
└─────────────────┘                └──────────────────────┘
```

## 4. 分析数据结构

### 4.1 AnalysisResult

VL分析返回的结果结构：

```csharp
public class AnalysisResult
{
    public bool Skipped { get; set; }           // 是否跳过分析
    public List<ImageGroup> Groups { get; set; } // 分组列表
    public string? RawResponse { get; set; }    // 原始响应
}

public class ImageGroup
{
    public List<int> ImageIndices { get; set; }  // 图片索引
    public int Subject { get; set; }              // 学科 (1-9)
    public int Grade { get; set; }               // 年级 (1-12)
    public string? Description { get; set; }      // 描述
}
```

### 4.2 ImageGroup 到 Mistake 的映射

每个ImageGroup会创建一个Mistake记录：

| ImageGroup字段 | Mistake字段 | 说明 |
|----------------|-------------|------|
| ImageIndices | ImagePaths | 通过索引从image_upload_record获取OSS路径 |
| Subject | Subject | 学科编号 |
| Grade | Grade | 年级编号 |
| Description | Comments | 描述信息 |

## 5. 分析流程

```
上传记录创建
    │
    ▼
状态 = PENDING
    │
    ▼
UploadAnalysisWorker 入队
    │
    ▼
状态 = PROCESSING
    │
    ▼
┌─────────────────────────────────────┐
│         VL 图片分析                   │
│                                     │
│  1. 下载OSS图片                     │
│  2. 压缩图片（长边768px）           │
│  3. Base64编码                     │
│  4. 发送SiliconFlow API            │
│  5. 解析响应JSON                   │
└─────────────────────────────────────┘
    │
    ├─── 成功 + 有分组 ──► 创建Mistake记录
    │
    ├─── 成功 + 无分组 ──► 状态=COMPLETED（待手动处理）
    │
    └─── 失败 ──► 状态=FAILED（待重试）
```

## 6. 图片处理

### 6.1 图片压缩

分析前将图片压缩到长边768像素（JPEG格式，质量85）：

- 减少视觉token数量
- 控制在模型上下文窗口内
- 9张图约27K视觉token

### 6.2 Base64编码

压缩后的图片转为Base64格式，通过API发送：

```
data:image/jpeg;base64,{base64_data}
```

## 7. 错误处理

| 错误类型 | 处理方式 | 状态变化 |
|----------|----------|----------|
| 图片加载失败 | 整体抛异常 | FAILED |
| API调用失败 | 重试N次后抛异常 | FAILED |
| 响应解析失败 | 返回空分组 | COMPLETED |
| 无有效分组 | 返回空分组 | COMPLETED |

## 8. 幂等性

- 同一上传记录只处理一次（通过状态检查）
- 重复入队不影响处理
- Mistake服务不再去重，每次调用创建新记录
