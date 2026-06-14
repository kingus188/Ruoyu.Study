# E2E 测试：错题驳回流程

## 测试场景
测试完整的错题驳回流程：
1. 学生上传图片 → 系统分析为错题 → 教师审核 → 教师驳回 → 学生删除记录

## 前置条件
- 所有服务正常运行（MockS3、Identity、Student、Mistake、UserPortal、TeacherPortal、AdminPortal）
- 测试用的图片存在于 tests/integration/fixtures/test_image.png
- 已清理测试数据

---

## 测试流程

### 0. 数据清理
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "DELETE FROM image_fingerprint; DELETE FROM image_upload_record;"
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "DELETE FROM mistake_practice; DELETE FROM mistake_item; DELETE FROM mistake_upload;"
```

---

### 1. 准备账号
```bash
# 登录 Identity 后台
curl -s -X POST http://localhost:5002/api/admin/session/login \
  -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"$ADMIN_BOOTSTRAP_PASSWORD"}' \
  -c /tmp/identity_admin_cookie.txt

# 获取学生和教师 ID
STUDENT_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",[]); print(next((u[\"userId\"] for u in items if u.get(\"phone\")==\"13800001111\",\"\")")
TEACHER_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",[]); print(next((u[\"userId\"] for u in items if u.get(\"phone\")==\"13800002222\",\"\")")

# 获取学生实体 ID
STUDENT_ID=$(grpcurl -plaintext \
  -import-path src/services/ruoyu.student/src/Contract/Protos \
  -proto student.proto \
  -d "{\"identityAccountId\":\"$STUDENT_USER_ID\"}" \
  localhost:5005 ruoyu.study.student.v1.StudentManagementGrpcService/GetStudentsByIdentityAccountId | python3 -c "import sys,json; d=json.load(sys.stdin); print(d[\"students\"][0][\"id\"] if d.get(\"students\") else \"\")")
```

---

### 2. 学生上传图片并标记为错题
```bash
# 学生登录
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')
STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"accessToken\"])")

# 上传图片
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

sleep 3
```

---

### 3. 验证上传记录状态
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, classification, subject, grade FROM image_upload_record WHERE id = '$RECORD_ID';"
```

预期：status=3 (Completed), classification=0 (Unknown)

---

### 4. 管理员指定为错题（触发分发）
```bash
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{
    \"studentId\": \"$STUDENT_ID\",
    \"subject\": 1,
    \"grade\": 7,
    \"classification\": 2
  }" | python3 -m json.tool

sleep 2
```

验证状态：
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, classification, subject, grade FROM image_upload_record WHERE id = '$RECORD_ID';"
```

预期：status=3 (Completed), classification=2 (Mistake)

---

### 5. 验证错题服务已有记录
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT source_upload_id, subject, grade FROM mistake_upload WHERE source_upload_id = '$RECORD_ID';"
```

---

### 6. 学生尝试删除已提交审核的记录（应该失败）
```bash
curl -s -X DELETE "http://localhost:5003/api/upload-record/$RECORD_ID?studentId=$STUDENT_ID" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -m json.tool
```

预期：{"success":false,"message":"记录已锁定，无法删除"}

---

### 7. 教师驳回错题
```bash
# 教师登录
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')
TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)[\"accessToken\"])")

# 获取待审核的错题
REVIEW_DETAIL=$(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN")
echo "$REVIEW_DETAIL" | python3 -m json.tool

# 获取错题条目 ID
MISTAKE_ITEM_ID=$(echo "$REVIEW_DETAIL" | python3 -c "import sys,json; items=json.load(sys.stdin).get(\"items\",[]); print(items[0][\"id\"] if items else \"\")")

# 驳回错题
curl -s -X POST "http://localhost:5004/api/mistake/$MISTAKE_ITEM_ID/return?studentId=$STUDENT_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d '{"returnReason": "图片拍摄不清晰，请重新拍摄"}' | python3 -m json.tool

sleep 1
```

---

### 8. 验证上传记录状态变为 Returned
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, status, classification, comments FROM image_upload_record WHERE id = '$RECORD_ID';"
```

预期：status=5 (Returned), classification=0 (Unknown), comments包含"退回"

---

### 9. 记录退回前的 OSS 文件（用于后续对比）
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

### 10. 学生删除退回的记录
```bash
curl -s -X DELETE "http://localhost:5003/api/upload-record/$RECORD_ID?studentId=$STUDENT_ID" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -m json.tool
```

预期：{"success":true,"message":"删除成功"}

---

### 11. 验证记录已删除和OSS图片已清理
#### 11.1 验证数据库记录已删除
```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT COUNT(*) FROM image_upload_record WHERE id = '$RECORD_ID';"
```

预期：COUNT=0

#### 11.2 验证OSS中的图片已被删除（对比删除前的文件列表）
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

## 测试完成！
