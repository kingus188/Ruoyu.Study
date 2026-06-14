# E2E 测试：管理员指定 + 教师审核错题

## 测试场景
当系统自动分析上传记录失败或无法确定分类/科目/年级时，管理员可以在管理后台手动指定，指定后，记录会直接提交给错题服务，教师可以在"待审核错题"里查看并审核。

## 前置条件
- 所有服务正常运行（MockS3、Identity、Student、Mistake、UserPortal、TeacherPortal、AdminPortal）
- 测试用的图片存在于 tests/integration/fixtures/test_image.png
- 已清理测试数据

---

## 测试流程

### 0. 数据清理
先清理各服务的测试数据：
```bash
# Student 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "DELETE FROM image_fingerprint; DELETE FROM image_upload_record;"

# Mistake 服务数据
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "DELETE FROM mistake_practice; DELETE FROM mistake_item; DELETE FROM process_log;"
```

---

### 1. 创建账号（如需要）
用 `admin`/`$ADMIN_BOOTSTRAP_PASSWORD` 登录 Identity 服务后台：
```bash
curl -s -X POST http://localhost:5002/api/admin/session/login \
  -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"$ADMIN_BOOTSTRAP_PASSWORD"}' \
  -c /tmp/identity_admin_cookie.txt
```

创建学生和教师账号（如果不存在）：
```bash
# 创建学生
curl -s -X POST http://localhost:5002/api/admin/users/phone \
  -H 'Content-Type: application/json' \
  -b /tmp/identity_admin_cookie.txt \
  -d '{"phone":"13800001111","remark":"student","nickname":"测试学生"}'

# 创建教师
curl -s -X POST http://localhost:5002/api/admin/users/phone \
  -H 'Content-Type: application/json' \
  -b /tmp/identity_admin_cookie.txt \
  -d '{"phone":"13800002222","remark":"teacher","nickname":"测试教师"}'
```

创建学生实体：
```bash
cd /Users/phil/Code/git/Ruoyu.Study
grpcurl -plaintext \
  -import-path src/services/ruoyu.student/src/Contract/Protos \
  -proto student.proto \
  -d "{\"name\":\"测试学生\",\"grade\":\"GRADE_PRIMARY_3\",\"identity_account_ids\":[\"$STUDENT_USER_ID\"]}" \
  localhost:5005 ruoyu.study.student.v1.StudentManagementGrpcService/CreateStudent
```

在教师后台注册教师：
```bash
# 先获取教师 userId
TEACHER_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",json.load(sys.stdin)); print(next((u[\"userId\"] for u in items if u.get(\"phone\")==\"13800002222\",\"\")")

curl -s -X POST http://localhost:5004/api/admin/teachers/by-user \
  -H 'Content-Type: application/json' \
  -H 'X-Admin-Key: test-admin-key-2026' \
  -d "{\"userId\":\"$TEACHER_USER_ID\",\"phone\":\"13800002222\",\"subjects\":[1],\"username\":\"测试教师\"}"
```

---

### 2. 学生登录并上传图片
学生登录：
```bash
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')

STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"accessToken\"])")

# 获取学生 ID
STUDENT_ID=$(curl -s http://localhost:5003/api/student/my \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"id\"])")
```

上传图片：
```bash
# 上传分片
PART_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -F "file=@/Users/phil/Code/git/Ruoyu.Study/tests/integration/fixtures/test_image.png;type=image/png")

PART_ID=$(echo "$PART_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"partId\"])")

# 提交记录
UPLOAD_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"partIds\":[\"$PART_ID\"]}")

RECORD_ID=$(echo "$UPLOAD_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"uploadRecordId\"])")
echo "RECORD_ID=$RECORD_ID"
```

等待 5 秒，系统自动分析完成：
```bash
sleep 5
```

---

### 3. 验证记录状态为 Unknown（需要管理员指定）
查看数据库：
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, jsonb_array_length(image_paths) AS image_count FROM image_upload_record WHERE id = '$RECORD_ID';"
```

> **预期结果**：status = 3 (Completed), image_count = 1（1 张图片待分配/审核）

---

### 4. 管理员按图片粒度分配
使用 Admin 后台 API，将上传记录中的图片分配为错题条目：
```bash
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{
    \"studentId\": \"$STUDENT_ID\",
    \"items\": [{
      \"classification\": 2,
      \"subject\": 1,
      \"grade\": 7,
      \"imageIndices\": [0]
    }]
  }" | python3 -m json.tool
```

再次查看数据库确认：
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, assigned_image_count FROM image_upload_record WHERE id = '$RECORD_ID';"
```

> **预期结果**：assigned_image_count = 1（1 张图片已分配到错题条目），错题服务中创建了 1 条 mistake_item（subject=1, grade=7）

---

### 5. 教师登录，查看"待审核错题"列表
教师登录：
```bash
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')

TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"accessToken\"])")
```

查看待审核错题：
```bash
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：能看到刚才管理员分配的记录作为待审核错题

---

### 6. 查看错题详情
```bash
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

---

## 替代流程：教师退回给学生

### 6. (替代) 教师把记录退回给学生
```bash
# 获取第一个错题的 ID
FIRST_MISTAKE_ID=$(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",[]); print(items[0][\"id\"] if items else \"\")")

# 退回错题
curl -s -X POST "http://localhost:5004/api/mistake/$FIRST_MISTAKE_ID/return?studentId=$STUDENT_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d '{"returnReason": "图片拍摄不清晰，请重新拍摄"}' | python3 -m json.tool
```

验证退回后的状态：
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, jsonb_array_length(image_paths) AS image_count FROM image_upload_record WHERE id = '$RECORD_ID';"
```

---

### 7. 记录退回前的 OSS 文件（用于后续对比）
```bash
echo "=== 退回前的 OSS 文件列表 ==="
UPLOAD_PATH_PREFIX=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c "SELECT image_paths->0 FROM image_upload_record WHERE id = '$RECORD_ID';" | sed 's/^"\(.*\)"$/\1/' | sed 's/\/[^\/]*$//')
echo "上传文件所在目录前缀: $UPLOAD_PATH_PREFIX"

curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, json
try:
    data = json.load(sys.stdin)
except:
    print('No files found')
    sys.exit(0)

keys = []
if 'Contents' in data:
    for item in data['Contents']:
        keys.append(item['Key'])
elif isinstance(data, dict):
    for key, val in data.items():
        if key == 'Contents':
            for item in val:
                keys.append(item['Key'])

if keys:
    print('Files to be deleted:')
    for k in keys:
        print(f'  {k}')
else:
    print('No files found')
"
```

> **预期结果**：能看到 uploads/ 目录下的文件

---

### 8. 用户删除退回的记录
```bash
curl -s -X DELETE "http://localhost:5003/api/upload-record/$RECORD_ID?studentId=$STUDENT_ID" \
  -H "Authorization: Bearer $STUDENT_TOKEN"
```

---

### 9. 验证记录已删除和OSS图片已清理
#### 9.1 验证数据库记录已删除
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT COUNT(*) FROM image_upload_record WHERE id = '$RECORD_ID';"
```

> **预期结果**：COUNT = 0（记录已被删除）

#### 9.2 验证OSS中的图片已被删除（对比删除前的文件列表）
```bash
echo "=== 删除后的 OSS 文件列表 ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, json
try:
    data = json.load(sys.stdin)
except:
    print('No files found')
    sys.exit(0)

keys = []
if 'Contents' in data:
    for item in data['Contents']:
        keys.append(item['Key'])
elif isinstance(data, dict):
    for key, val in data.items():
        if key == 'Contents':
            for item in val:
                keys.append(item['Key'])

if keys:
    print('WARNING: Files still exist:')
    for k in keys:
        print(f'  {k}')
else:
    print('SUCCESS: No files found in uploads/ - all files deleted as expected')
"
```

> **预期结果**：显示 "SUCCESS: No files found in uploads/ - all files deleted as expected"
> **关键验证**：确认之前记录的文件已不存在

---

## 主流程：教师审核通过错题

### 8. (主流程) 教师审核错题条目
```bash
# 获取错题条目 ID
MISTAKE_ITEM_ID=$(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",[]); print(items[0][\"id\"] if items else \"\")")

# 审核通过
curl -s -X POST "http://localhost:5004/api/mistake/review-item" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{
    \"id\": \"$MISTAKE_ITEM_ID\",
    \"reviewStatus\": 2
  }"
```

### 9. 完成审核批次
```bash
curl -s -X POST "http://localhost:5004/api/mistake/complete-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"sourceUploadId\": \"$RECORD_ID\"}"
```

---

### 10. 验证图片迁移和上传记录删除
#### 10.1 记录迁移前的 uploads/ 文件（用于后续对比）
```bash
echo "=== 迁移前的 uploads/ 文件 ==="
UPLOAD_FILE_COUNT=$(curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, json
try:
    data = json.load(sys.stdin)
    keys = []
    if 'Contents' in data:
        for item in data['Contents']:
            keys.append(item['Key'])
    if keys:
        print(f'{len(keys)} files found:')
        for k in keys:
            print(f'  {k}')
    else:
        print('0')
except:
    print('0')
")
echo "$UPLOAD_FILE_COUNT"
```

#### 10.2 验证 OSS 中的图片已迁移到 mistakes/
```bash
echo "=== 迁移后的 OSS 文件 ==="
curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
uploads_count = 0
mistakes_count = 0
for key in root.findall('Contents'):
    k = key.find('Key')
    if k is not None:
        if k.text.startswith('uploads/'):
            uploads_count += 1
        elif k.text.startswith('mistakes/'):
            mistakes_count += 1
            print(f'  {k.text}')

if uploads_count > 0:
    print(f'WARNING: {uploads_count} files still in uploads/ (should be 0)')
else:
    print(f'SUCCESS: All files migrated, {mistakes_count} files in mistakes/')
"
```

> **预期结果**：
> - 显示所有迁移到 `mistakes/` 的文件
> - 显示 "SUCCESS: All files migrated, X files in mistakes/"
> - uploads/ 目录文件数为 0

#### 10.3 验证错题数据库中的路径已更新
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT source_regions FROM mistake_item WHERE source_upload_id = '$RECORD_ID';"
```

> **预期结果**：source_regions 中的路径以 `mistakes/` 开头（**不是** `uploads/`）

#### 10.4 验证上传记录已被删除
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT COUNT(*) FROM image_upload_record WHERE id = '$RECORD_ID';"
```

> **预期结果**：COUNT = 0（审核通过后上传记录已被自动删除）

---

## 测试完成！
