# OSS 对象管理 - 数据库设计文档

## 1. 概述

OSS 对象管理模块主要依赖 OSS 存储服务本身，而非数据库存储。数据库中仅存储与对象关联的元数据（图片指纹）。

## 2. 相关数据表

### 2.1 image_fingerprint（图片指纹表）

存储图片的唯一指纹，与 OSS 对象路径关联。

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| id | UUID | PRIMARY KEY | 唯一标识符 |
| hash | VARCHAR(64) | NOT NULL | 图片SHA256哈希值 |
| student_id | VARCHAR(36) | NOT NULL | 学生唯一标识 |
| upload_record_id | UUID | NOT NULL, FK | 关联的上传记录ID |
| image_index | INT | NOT NULL | 图片在上传记录中的原始索引 |
| oss_path | TEXT | NOT NULL | OSS存储路径 |
| created_at | TIMESTAMP | NOT NULL | 创建时间 |

**索引设计：**
- `idx_image_fingerprint_oss_path` ON (oss_path)

**查询示例：**

```sql
-- 获取所有已注册的 OSS 路径
SELECT DISTINCT oss_path FROM image_fingerprint;

-- 获取指定路径的指纹信息
SELECT * FROM image_fingerprint WHERE oss_path = '/path/to/file.jpg';

-- 获取指定上传记录的关联路径
SELECT oss_path FROM image_fingerprint WHERE upload_record_id = 'uuid';
```

## 3. 路径管理策略

### 3.1 路径格式

| 桶类型 | 路径格式 | 示例 |
|--------|----------|------|
| Uploads | `uploads/{student_id}/{timestamp}_{uuid}.{ext}` | `uploads/student-123/20250606_abc123.jpg` |
| Mistakes | `mistakes/{student_id}/{timestamp}_{uuid}.{ext}` | `mistakes/student-123/20250606_def456.jpg` |
| Questions | `questions/{timestamp}_{uuid}.{ext}` | `questions/20250606_ghi789.jpg` |
| Others | `others/{timestamp}_{uuid}.{ext}` | `others/20250606_jkl012.jpg` |

### 3.2 路径转换规则

移动对象时的路径转换：

```csharp
// 从 uploads 移动到 mistakes
if (sourcePath.StartsWith("uploads/"))
    newPath = "mistakes" + sourcePath.Substring(7);
else
    newPath = $"mistakes/{sourcePath}";
```

## 4. 清理策略

### 4.1 孤立对象清理

识别 OSS 中存在但数据库中无引用的对象：

```sql
-- 查找可能的孤立对象（需要结合 OSS 遍历）
SELECT DISTINCT oss_path FROM image_fingerprint
WHERE oss_path LIKE 'uploads/%';
```

### 4.2 指纹与对象一致性

删除 OSS 对象时应同时清理指纹数据：

```csharp
// 删除对象前清理指纹
await _fingerprintRepository.RemoveByOssPathAsync(objectPath);
await _unitOfWork.SaveChangesAsync();
await _ossService.DeleteAsync(objectPath);
```

## 5. 外键关系

```
┌──────────────────────┐
│  image_fingerprint   │
│  (图片指纹表)        │
│                      │
│  • oss_path ─────────┼──→ OSS 对象
│  • upload_record_id ──┼──→ image_upload_record(id)
└──────────────────────┘
```

## 6. 数据完整性

- oss_path 字段记录 OSS 存储路径
- 删除 image_fingerprint 时应验证 OSS 对象是否可删除
- 移动 image_fingerprint.oss_path 时应使用事务保证一致性
