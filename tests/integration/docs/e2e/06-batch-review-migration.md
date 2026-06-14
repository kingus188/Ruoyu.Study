# E2E 测试：批量审核通过后自动迁移图片路径和删除上传记录

## 测试场景

验证批量审核错题时的核心功能：
1. 批量审核通过错题
2. 每个上传记录单独判断是否需要迁移图片路径
3. 自动将图片从 `uploads/` 迁移到 `mistakes/`
4. 自动删除已全部审核通过的上传记录
5. 未全部审核通过的上传记录不触发迁移和删除

## 前置条件

- 所有服务正常运行（MockS3、Identity、Student、Mistake、UserPortal、TeacherPortal）
- 测试用的图片存在于 `tests/integration/fixtures/test_image.png`
- 已清理测试数据

---

## 测试流程

### 0. 数据清理

先清理各服务的测试数据：

```bash
# Student 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "DELETE FROM image_fingerprint; DELETE FROM image_upload_record; DELETE FROM student_profile;"

# Mistake 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "DELETE FROM mistake_practice; DELETE FROM mistake_item; DELETE FROM process_log;"

# 清理 OSS
curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
keys = [k.find('Key').text for k in root.findall('Contents') if k.find('Key') is not None]
for key in keys:
    import os
    os.system(f'curl -s -X DELETE \"http://localhost:8333/ruoyu-study/{key}\" > /dev/null')
"
```

---

### 1. 准备账号

#### 1.1 管理员登录

```bash
curl -s -X POST http://localhost:5002/api/admin/session/login \
  -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"$ADMIN_BOOTSTRAP_PASSWORD"}' \
  -c /tmp/identity_admin_cookie.txt
```

#### 1.2 创建学生和教师账号（如果不存在）

```bash
# 创建学生（13800001111）
STUDENT_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | \
  python3 -c "import sys,json; d=json.load(sys.stdin); items=d.get('items',d) if isinstance(d,dict) else d; print(next((u['userId'] for u in items if u.get('phone')=='13800001111'), ''))")

if [ -z "$STUDENT_USER_ID" ]; then
  STUDENT_USER=$(curl -s -X POST http://localhost:5002/api/admin/users/phone \
    -H 'Content-Type: application/json' \
    -b /tmp/identity_admin_cookie.txt \
    -d '{"phone":"13800001111","remark":"student","nickname":"测试学生","displayName":"测试学生"}')
  STUDENT_USER_ID=$(echo "$STUDENT_USER" | python3 -c "import sys,json; print(json.load(sys.stdin)['userId'])")
fi
echo "STUDENT_USER_ID=$STUDENT_USER_ID"

# 创建教师（13800002222）
TEACHER_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | \
  python3 -c "import sys,json; d=json.load(sys.stdin); items=d.get('items',d) if isinstance(d,dict) else d; print(next((u['userId'] for u in items if u.get('phone')=='13800002222'), ''))")

if [ -z "$TEACHER_USER_ID" ]; then
  TEACHER_USER=$(curl -s -X POST http://localhost:5002/api/admin/users/phone \
    -H 'Content-Type: application/json' \
    -b /tmp/identity_admin_cookie.txt \
    -d '{"phone":"13800002222","remark":"teacher","nickname":"测试教师","displayName":"测试教师"}')
  TEACHER_USER_ID=$(echo "$TEACHER_USER" | python3 -c "import sys,json; print(json.load(sys.stdin)['userId'])")
fi
echo "TEACHER_USER_ID=$TEACHER_USER_ID"
```

#### 1.3 创建学生实体

```bash
cd /Users/phil/Code/git/Ruoyu.Study
STUDENT_RESULT=$(grpcurl -plaintext \
  -import-path src/services/ruoyu.student/src/Contract/Protos \
  -proto student.proto \
  -d "{\"name\":\"测试学生\",\"grade\":\"GRADE_PRIMARY_3\",\"identityAccountIds\":[\"$STUDENT_USER_ID\"]}" \
  localhost:5005 ruoyu.study.student.v1.StudentManagementGrpcService/CreateStudent)
STUDENT_ID=$(echo "$STUDENT_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['id'])")
echo "STUDENT_ID=$STUDENT_ID"
```

#### 1.4 注册教师

```bash
# 检查 Teacher Portal 的 Admin API Key（应该是 test-admin-key-2026）
# 注册教师，配置学科：数学(2)
curl -s -X POST http://localhost:5004/api/admin/teachers/by-user \
  -H 'Content-Type: application/json' \
  -H 'X-Admin-Key: test-admin-key-2026' \
  -d "{\"userId\":\"$TEACHER_USER_ID\",\"phone\":\"13800002222\",\"subjects\":[2],\"username\":\"测试教师\"}" || true
```

---

### 2. 学生上传多个错题记录（3 条记录）

#### 2.1 学生登录

```bash
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')
STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
```

#### 2.2 上传 3 条记录，每条记录包含 1 张图片

```bash
RECORD_IDS=()

# 循环 3 次，分别上传 3 条记录
for i in {1..3}; do
  # 上传分片
  PART_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
    -H "Authorization: Bearer $STUDENT_TOKEN" \
    -F "file=@/Users/phil/Code/git/Ruoyu.Study/tests/integration/fixtures/test_image.png;type=image/png")
  PART_ID=$(echo "$PART_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['partId'])")
  
  # 提交记录
  UPLOAD_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload \
    -H "Authorization: Bearer $STUDENT_TOKEN" \
    -H 'Content-Type: application/json' \
    -d "{\"studentId\":\"$STUDENT_ID\",\"partIds\":[\"$PART_ID\"]}")
  RECORD_ID=$(echo "$UPLOAD_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['uploadRecordId'])")
  
  RECORD_IDS+=("$RECORD_ID")
  echo "Record $i ID: $RECORD_ID"
  
  sleep 1
done

echo "All Record IDs: ${RECORD_IDS[@]}"
```

#### 2.3 为每条记录创建多个错题条目

**记录 1：创建 2 个错题条目**

```bash
RECORD_ID1=${RECORD_IDS[0]}
echo "=== 创建记录 1 的错题条目 ==="

# 转错题，创建第 1 个条目
curl -s -X POST "http://localhost:5004/api/upload-record/$RECORD_ID1/convert-to-mistake" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":2,\"grade\":3}"

# 再创建第 2 个条目（同一条记录的第二个错题）
curl -s -X POST "http://localhost:5004/api/upload-record/$RECORD_ID1/convert-to-mistake" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":2,\"grade\":3}"
```

**记录 2：创建 1 个错题条目**

```bash
RECORD_ID2=${RECORD_IDS[1]}
echo "=== 创建记录 2 的错题条目 ==="

curl -s -X POST "http://localhost:5004/api/upload-record/$RECORD_ID2/convert-to-mistake" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":2,\"grade\":3}"
```

**记录 3：创建 2 个错题条目**

```bash
RECORD_ID3=${RECORD_IDS[2]}
echo "=== 创建记录 3 的错题条目 ==="

curl -s -X POST "http://localhost:5004/api/upload-record/$RECORD_ID3/convert-to-mistake" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":2,\"grade\":3}"

curl -s -X POST "http://localhost:5004/api/upload-record/$RECORD_ID3/convert-to-mistake" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":2,\"grade\":3}"
```

---

### 3. 教师登录并获取待审核错题

#### 3.1 教师登录

```bash
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')
TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
```

#### 3.2 获取待审核错题列表，收集错题 ID

```bash
echo "=== 获取待审核错题 ==="
PENDING_ITEMS=$(curl -s -X GET "http://localhost:5004/api/mistake/pending-items" \
  -H "Authorization: Bearer $TEACHER_TOKEN")

echo "$PENDING_ITEMS" | python3 -m json.tool

# 提取错题 ID
MISTAKE_IDS=($(echo "$PENDING_ITEMS" | python3 -c "
import sys, json
data = json.load(sys.stdin)
for item in data.get('data', []):
    print(item['id'])
"))

echo "Found ${#MISTAKE_IDS[@]} mistake items:"
for i in "${!MISTAKE_IDS[@]}"; do
  echo "  Mistake $((i+1)): ${MISTAKE_IDS[$i]}"
done
```

#### 3.3 获取每个错题对应的 sourceUploadId

```bash
echo "=== 获取错题详情 ==="
for MISTAKE_ID in "${MISTAKE_IDS[@]}"; do
  MISTAKE_DETAIL=$(curl -s -X GET "http://localhost:5004/api/mistake/$MISTAKE_ID" \
    -H "Authorization: Bearer $TEACHER_TOKEN")
  SOURCE_UPLOAD_ID=$(echo "$MISTAKE_DETAIL" | python3 -c "
import sys, json
data = json.load(sys.stdin)
print(data.get('sourceUploadId', ''))
")
  echo "Mistake $MISTAKE_ID → SourceUploadId: $SOURCE_UPLOAD_ID"
done
```

---

### 4. 验证初始状态（审核前）

#### 4.1 验证 OSS 中的图片都在 `uploads/` 目录

```bash
echo "=== 审核前的 OSS 文件列表 ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'uploads/ 目录下的文件数: {count}')
"

echo "=== mistakes/ 目录应该为空 ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'mistakes/ 目录下的文件数: {count} (预期: 0)')
"
```

#### 4.2 验证上传记录都存在

```bash
echo "=== 审核前的上传记录 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "
SELECT id, student_id, status 
FROM image_upload_record 
WHERE id IN ('${RECORD_IDS[0]}', '${RECORD_IDS[1]}', '${RECORD_IDS[2]}');
"
```

---

### 5. 分批审核：只审核部分记录的错题

#### 5.1 审核记录 1 的全部 2 个错题（全部审核通过），记录 2 的 1 个错题，记录 3 的 1 个错题（留 1 个不审核）

首先获取每条记录对应的错题 ID：

```bash
echo "=== 获取每条记录的错题 ==="

# 记录 1 的错题
RECORD1_MISTAKES=()
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID1" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

RECORD1_MISTAKES=($(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID1" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "
import sys, json
data = json.load(sys.stdin)
for item in data.get('items', []):
    print(item['id'])
"))
echo "记录 1 的错题: ${RECORD1_MISTAKES[@]}"

# 记录 2 的错题
RECORD2_MISTAKES=()
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID2" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

RECORD2_MISTAKES=($(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID2" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "
import sys, json
data = json.load(sys.stdin)
for item in data.get('items', []):
    print(item['id'])
"))
echo "记录 2 的错题: ${RECORD2_MISTAKES[@]}"

# 记录 3 的错题
RECORD3_MISTAKES=()
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

RECORD3_MISTAKES=($(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "
import sys, json
data = json.load(sys.stdin)
for item in data.get('items', []):
    print(item['id'])
"))
echo "记录 3 的错题: ${RECORD3_MISTAKES[@]}"
```

#### 5.2 构建批量审核请求（使用 items 数组，每个错题单独指定学科和年级）

**审核策略：**
- 记录 1 的 2 个错题 → 全部审核通过 ✓
- 记录 2 的 1 个错题 → 审核通过 ✓
- 记录 3 的第 1 个错题 → 审核通过 ✓
- 记录 3 的第 2 个错题 → **不审核**（保留为待审核状态）

```bash
# 构建 items 数组
ITEMS_JSON="["
first=true

# 记录 1 的错题
for MISTAKE_ID in "${RECORD1_MISTAKES[@]}"; do
  if [ "$first" = false ]; then
    ITEMS_JSON="$ITEMS_JSON,"
  fi
  first=false
  ITEMS_JSON="$ITEMS_JSON{\"id\":\"$MISTAKE_ID\",\"subject\":2,\"grade\":3}"
done

# 记录 2 的错题
for MISTAKE_ID in "${RECORD2_MISTAKES[@]}"; do
  if [ "$first" = false ]; then
    ITEMS_JSON="$ITEMS_JSON,"
  fi
  first=false
  ITEMS_JSON="$ITEMS_JSON{\"id\":\"$MISTAKE_ID\",\"subject\":2,\"grade\":3}"
done

# 记录 3 的第 1 个错题（只取第一个）
if [ ${#RECORD3_MISTAKES[@]} -gt 0 ]; then
  if [ "$first" = false ]; then
    ITEMS_JSON="$ITEMS_JSON,"
  fi
  first=false
  ITEMS_JSON="$ITEMS_JSON{\"id\":\"${RECORD3_MISTAKES[0]}\",\"subject\":2,\"grade\":3}"
fi

ITEMS_JSON="$ITEMS_JSON]"

echo "=== 批量审核请求 ==="
echo "Items: $ITEMS_JSON"

# 执行批量审核
BATCH_REVIEW_REQUEST="{
  \"items\": $ITEMS_JSON,
  \"reviewStatus\": 2,
  \"reviewComment\": \"批量审核通过\"
}"

curl -s -X POST "http://localhost:5004/api/mistake/batch-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "$BATCH_REVIEW_REQUEST" | python3 -m json.tool

sleep 2
```

---

### 6. 验证审核结果（关键检查！）

#### 6.1 验证记录 1 和记录 2 的上传记录已删除，记录 3 还存在

```bash
echo "=== 验证上传记录状态 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "
SELECT id, student_id, status 
FROM image_upload_record 
WHERE id IN ('${RECORD_IDS[0]}', '${RECORD_IDS[1]}', '${RECORD_IDS[2]}');
"

# 检查记录 1 是否存在（应该不存在）
COUNT_RECORD1=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c "
SELECT COUNT(*) FROM image_upload_record WHERE id = '${RECORD_IDS[0]}';
")

# 检查记录 2 是否存在（应该不存在）
COUNT_RECORD2=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c "
SELECT COUNT(*) FROM image_upload_record WHERE id = '${RECORD_IDS[1]}';
")

# 检查记录 3 是否存在（应该还存在）
COUNT_RECORD3=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c "
SELECT COUNT(*) FROM image_upload_record WHERE id = '${RECORD_IDS[2]}';
")

echo ""
echo "记录 1 (${RECORD_IDS[0]}): 存在? $([ "$COUNT_RECORD1" -gt 0 ] && echo "是" || echo "否")"
echo "记录 2 (${RECORD_IDS[1]}): 存在? $([ "$COUNT_RECORD2" -gt 0 ] && echo "是" || echo "否")"
echo "记录 3 (${RECORD_IDS[2]}): 存在? $([ "$COUNT_RECORD3" -gt 0 ] && echo "是" || echo "否")"
echo ""
echo "预期结果："
echo "  记录 1: 否（已全部审核通过，已删除）"
echo "  记录 2: 否（已全部审核通过，已删除）"
echo "  记录 3: 是（还有待审核错题，未删除）"
```

#### 6.2 验证 OSS 图片路径迁移

```bash
echo "=== 验证 OSS 图片迁移 ==="

echo "--- uploads/ 目录 ---"
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'uploads/ 目录下的文件数: {count}')
"

echo "--- mistakes/ 目录 ---"
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'mistakes/ 目录下的文件数: {count}')
"
```

**预期结果：**
- `uploads/` 目录应该只剩下 **记录 3** 的图片（因为记录 3 还有待审核错题）
- `mistakes/` 目录应该有 **记录 1 和记录 2** 的图片（已迁移）

#### 6.3 验证错题数据库中的图片路径已更新

```bash
echo "=== 验证错题数据库中的图片路径 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "
SELECT id, source_upload_id, review_status, 
       (source_regions->0->>'sourceImagePath') as image_path
FROM mistake_item
WHERE source_upload_id IN ('${RECORD_IDS[0]}', '${RECORD_IDS[1]}', '${RECORD_IDS[2]}');
"
```

**预期结果：**
- 记录 1 和 2 的错题 → `image_path` 应该以 `mistakes/` 开头
- 记录 3 已审核的错题 → `image_path` 应该以 `mistakes/` 开头
- 记录 3 未审核的错题 → `image_path` 应该以 `uploads/` 开头

---

### 7. 审核记录 3 剩余的错题，验证记录 3 也被删除

#### 7.1 获取记录 3 剩余的待审核错题

```bash
echo "=== 获取记录 3 剩余的错题 ==="
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

# 获取剩余错题 ID
REMAINING_MISTAKE_ID=$(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "
import sys, json
data = json.load(sys.stdin)
for item in data.get('items', []):
    if item['reviewStatus'] == 1:
        print(item['id'])
        break
")
echo "Remaining mistake ID: $REMAINING_MISTAKE_ID"
```

#### 7.2 审核通过这条错题

```bash
curl -s -X POST "http://localhost:5004/api/mistake/batch-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{
    \"items\": [{\"id\":\"$REMAINING_MISTAKE_ID\",\"subject\":2,\"grade\":3}],
    \"reviewStatus\": 2,
    \"reviewComment\": \"审核通过剩余错题\"
  }" | python3 -m json.tool

sleep 2
```

#### 7.3 验证记录 3 的上传记录已被删除

```bash
echo "=== 最终验证：所有上传记录应该都已删除 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "
SELECT id, student_id, status 
FROM image_upload_record 
WHERE id IN ('${RECORD_IDS[0]}', '${RECORD_IDS[1]}', '${RECORD_IDS[2]}');
"

# 验证 OSS
echo ""
echo "=== 最终 OSS 状态 ==="
echo "--- uploads/ 目录（应该为空）---"
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'uploads/ 目录下的文件数: {count} (预期: 0)')
"

echo "--- mistakes/ 目录（应该有所有图片）---"
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'mistakes/ 目录下的文件数: {count} (预期: 3)')
"
```

---

## 测试完成！

---

## 验证清单

| # | 测试项 | 预期结果 |
|---|--------|----------|
| 1 | 批量审核通过后，记录 1（全部错题已审核）的上传记录被删除 | ✅ 不存在 |
| 2 | 批量审核通过后，记录 2（全部错题已审核）的上传记录被删除 | ✅ 不存在 |
| 3 | 批量审核通过后，记录 3（还有待审核错题）的上传记录还存在 | ✅ 存在 |
| 4 | 记录 1 和 2 的图片从 `uploads/` 迁移到 `mistakes/` | ✅ 已迁移 |
| 5 | 记录 3 的图片还在 `uploads/`（未全部审核） | ✅ 未迁移 |
| 6 | 错题数据库中的路径已更新为 `mistakes/` | ✅ 已更新 |
| 7 | 审核完记录 3 的最后一道错题后，记录 3 也被删除 | ✅ 已删除 |
| 8 | 最终所有图片都在 `mistakes/`，`uploads/` 为空 | ✅ |

---

## 关键测试点

⚠️ **最重要的验证**：
1. 批量审核时，每个 `sourceUploadId` **单独判断**是否需要迁移
2. 只有当一个上传记录的**所有**错题都已审核通过时，才触发迁移和删除
3. 多个上传记录可以在一次批量审核中同时处理，但独立判断
