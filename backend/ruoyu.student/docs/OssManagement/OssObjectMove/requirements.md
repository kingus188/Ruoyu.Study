# OSS 对象移动 - 需求文档

## 1. 概述

将 OSS 对象从一个位置移动到另一个位置，支持跨桶移动，主要用于错题确认后图片迁移。

## 2. 功能需求

### 2.1 移动 OSS 对象

将 OSS 对象从一个位置移动到指定桶。

| 项目 | 说明 |
|------|------|
| **输入** | 源路径、目标桶类型（Mistakes/Questions） |
| **输出** | 布尔值成功响应、新路径 |
| **业务规则** | - 不允许移动到 Uploads 桶 <br> - 自动调整路径前缀 <br> - 先复制后删除源文件（原子性） |

## 3. 路径转换规则

| 桶类型 | 路径前缀 |
|--------|----------|
| Mistakes | mistakes/ |
| Questions | questions/ |

```csharp
// 从 uploads 移动到 mistakes
if (sourcePath.StartsWith("uploads/"))
    newPath = "mistakes" + sourcePath.Substring(7);
else
    newPath = $"mistakes/{sourcePath}";
```

## 4. 非功能需求

- 移动操作应保证原子性（复制成功后才删除源文件）
- 移动操作不可逆，建议操作前确认目标位置
