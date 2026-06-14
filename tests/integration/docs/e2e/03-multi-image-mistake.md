# E2E 测试：多图片错题审核流程

## 测试场景
测试一条上传记录包含多张图片时的完整流程：
1. 学生上传包含多张图片的记录
2. 图片存储在 `uploads/` 目录
3. 管理员指定为错题
4. 教师审核通过
5. 所有图片从 `uploads/` 迁移到 `mistakes/`
6. 上传记录自动删除

## 前置条件
- 所有服务正常运行（MockS3、Identity、Student、Mistake、UserPortal、TeacherPortal、AdminPortal）
- 测试用的图片存在于 tests/integration/fixtures/ 目录（test_image_1.png, test_image_2.png, test_image_3.png）
- 已清理测试数据

---

## 测试流程

### 0. 数据清理
```bash
# Student 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "DELETE FROM image_fingerprint; DELETE FROM image_upload_record;"

# Mistake 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "DELETE FROM mistake_practice; DELETE FROM mistake_item; DELETE FROM process_log;"

# 清理 OSS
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

echo "数据清理完成"
```

---

### 1. 学生登录并上传多张图片
```bash
# 学生登录（登录响应中包含 students 数组，选择第一个学生）
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')
STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
STUDENT_ID=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['students'][0]['id'])")
echo "STUDENT_ID=$STUDENT_ID"

# 上传第1张图片
echo "=== 上传第1张图片 ==="
PART1_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -F "file=@/Users/phil/Code/git/Ruoyu.Study/tests/integration/fixtures/test_image_1.png;type=image/png")
PART1_ID=$(echo "$PART1_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['partId'])")
echo "PART1_ID=$PART1_ID"

# 上传第2张图片
echo "=== 上传第2张图片 ==="
PART2_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -F "file=@/Users/phil/Code/git/Ruoyu.Study/tests/integration/fixtures/test_image_2.png;type=image/png")
PART2_ID=$(echo "$PART2_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['partId'])")
echo "PART2_ID=$PART2_ID"

# 上传第3张图片
echo "=== 上传第3张图片 ==="
PART3_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -F "file=@/Users/phil/Code/git/Ruoyu.Study/tests/integration/fixtures/test_image_3.png;type=image/png")
PART3_ID=$(echo "$PART3_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['partId'])")
echo "PART3_ID=$PART3_ID"

# 提交包含多张图片的记录（使用Python构建JSON以避免shell转义问题）
echo "=== 提交上传记录 ==="
PAYLOAD=$(python3 -c "
import json
print(json.dumps({'studentId': '$STUDENT_ID', 'partIds': ['$PART1_ID', '$PART2_ID', '$PART3_ID']}))
")
UPLOAD_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "$PAYLOAD")
RECORD_ID=$(echo "$UPLOAD_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['uploadRecordId'])")
echo "RECORD_ID=$RECORD_ID"

sleep 3
```

---

### 3. 验证多张图片都存储在 uploads/ 目录
```bash
echo "=== 验证 uploads/ 目录中的文件 ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = 0
for key in root.findall('Contents'):
    k = key.find('Key')
    s = key.find('Size')
    if k is not None and k.text.endswith('.jpg'):
        count += 1
        print(str(count) + '. ' + k.text)
print('Total images in uploads/: ' + str(count))
"

echo "=== 验证数据库中的图片路径 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT image_paths FROM image_upload_record WHERE id = '$RECORD_ID';"
```

> **预期结果**：
> - uploads/ 目录中有 3 张图片
> - 数据库 image_paths 数组包含 3 个路径，都以 `uploads/` 开头

---

### 4. 验证没有 mistakes/ 目录的文件
```bash
echo "=== 验证 mistakes/ 目录为空 ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'Mistakes directory files: {count} (expected: 0)')
"
```

> **预期结果**：mistakes/ 目录中没有任何文件

---

### 5. 管理员指定为错题
```bash
echo "=== 管理员指定为错题 ==="
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{
    \"studentId\": \"$STUDENT_ID\",
    \"subject\": 1,
    \"grade\": 7,
    \"classification\": 2
  }" | python3 -m json.tool

sleep 3

echo "=== 验证错题数据库中的 source_regions ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT source_regions FROM mistake_item WHERE source_upload_id = '$RECORD_ID';"
```

> **预期结果**：source_regions 包含 3 个路径，都以 `uploads/` 开头

---

### 6. 教师登录并审核错题
```bash
# 教师登录
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')
TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")

# 获取错题条目 ID
MISTAKE_ITEM_ID=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -t -A -c "SELECT id FROM mistake_item WHERE source_upload_id = '$RECORD_ID' LIMIT 1;")
echo "MISTAKE_ITEM_ID=$MISTAKE_ITEM_ID"

# 审核通过
echo "=== 教师审核通过 ==="
curl -s -X POST "http://localhost:5004/api/mistake/review-item" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"id\":\"$MISTAKE_ITEM_ID\",\"reviewStatus\":2,\"reviewComment\":\"确认错题\"}"

# 完成审核批次
echo "=== 完成审核批次 ==="
curl -s -X POST "http://localhost:5004/api/mistake/complete-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"sourceUploadId\":\"$RECORD_ID\"}"

sleep 2
```

---

### 7. 验证所有图片都已迁移到 mistakes/ 目录
```bash
echo "=== 验证 OSS 文件迁移 ==="
curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
uploads_count = 0
mistakes_count = 0
mistakes_files = []

for key in root.findall('Contents'):
    k = key.find('Key')
    if k is not None:
        if k.text.startswith('uploads/') and k.text.endswith('.jpg'):
            uploads_count += 1
        elif k.text.startswith('mistakes/') and k.text.endswith('.jpg'):
            mistakes_count += 1
            mistakes_files.append(k.text)

print(f'uploads/ 目录中的图片: {uploads_count} (expected: 0)')
print(f'mistakes/ 目录中的图片: {mistakes_count} (expected: 3)')
print()
if mistakes_files:
    print('mistakes/ 中的文件:')
    for f in mistakes_files:
        print(f'  {f}')
"
```

> **预期结果**：
> - uploads/ 目录中没有任何图片（count = 0）
> - mistakes/ 目录中有 3 张图片（count = 3）
> - 显示所有迁移后的文件路径

---

### 8. 验证错题数据库中的路径已更新
```bash
echo "=== 验证错题数据库中的路径已更新 ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT source_regions FROM mistake_item WHERE source_upload_id = '$RECORD_ID';"
```

> **预期结果**：source_regions 中的所有路径都以 `mistakes/` 开头（**不是** `uploads/`）

---

### 9. 验证学生端和教师端都能正确访问图片
```bash
# 获取图片路径
MISTAKE_IMAGE_PATH=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -t -A -c "SELECT source_regions->0->>'sourceImagePath' FROM mistake_item WHERE source_upload_id = '$RECORD_ID' LIMIT 1;")
ENCODED_PATH=$(python3 -c "import urllib.parse; print(urllib.parse.quote('$MISTAKE_IMAGE_PATH', safe=''))")

echo "=== 测试图片访问 ==="
echo "图片路径: $MISTAKE_IMAGE_PATH"

echo -e "\n学生端 (5003):"
curl -s -o /dev/null -w "  HTTP %{http_code}, Size: %{size_download} bytes\n" \
  "http://localhost:5003/api/image?path=$ENCODED_PATH"

echo -e "\n教师端 (5004):"
curl -s -o /dev/null -w "  HTTP %{http_code}, Size: %{size_download} bytes\n" \
  "http://localhost:5004/api/image?path=$ENCODED_PATH"

echo -e "\n=== 学生端错题详情 API ==="
curl -s "http://localhost:5003/api/mistake/$MISTAKE_ITEM_ID" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -c "
import sys, json
data = json.load(sys.stdin)
print(f'  ImageUrls: {data.get(\"imageUrls\")}')
print(f'  ThumbnailUrls: {data.get(\"thumbnailUrls\")}')
"
```

> **预期结果**：
> - 两个端口都返回 HTTP 200
> - imageUrls 和 thumbnailUrls 都以 `mistakes/` 开头

---

### 10. 验证上传记录已被删除
```bash
echo "=== 验证上传记录已被删除 ==="
RECORD_COUNT=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c "SELECT COUNT(*) FROM image_upload_record WHERE id = '$RECORD_ID';")
echo "记录数量: $RECORD_COUNT (expected: 0)"
```

> **预期结果**：COUNT = 0

---

## 测试完成！

### 完整验证清单

| # | 检查项 | 预期结果 |
|---|--------|---------|
| 1 | uploads/ 中有 3 张图片 | ✅ 3 |
| 2 | mistakes/ 中有 0 张图片（迁移前） | ✅ 0 |
| 3 | source_regions 包含 3 个 uploads/ 路径 | ✅ |
| 4 | 迁移后 uploads/ 中有 0 张图片 | ✅ 0 |
| 5 | 迁移后 mistakes/ 中有 3 张图片 | ✅ 3 |
| 6 | source_regions 更新为 mistakes/ 路径 | ✅ |
| 7 | 学生端能访问图片 | ✅ HTTP 200 |
| 8 | 教师端能访问图片 | ✅ HTTP 200 |
| 9 | 上传记录已删除 | ✅ COUNT = 0 |
