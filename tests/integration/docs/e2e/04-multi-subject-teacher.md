# E2E 测试：多学科教师的学科切换功能

## 测试场景
验证当教师拥有多个学科权限时，可以在待审核错题列表和错题列表中切换不同的学科，只查看对应科目的错题。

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

### 1. 创建多学科教师账号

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
  python3 -c "import sys,json; d=json.load(sys.stdin); items=d.get('items',d); print(next((u['userId'] for u in items if u.get('phone')=='13800001111'), ''))")

if [ -z "$STUDENT_USER_ID" ]; then
  STUDENT_USER=$(curl -s -X POST http://localhost:5002/api/admin/users/phone \
    -H 'Content-Type: application/json' \
    -b /tmp/identity_admin_cookie.txt \
    -d '{"phone":"13800001111","remark":"student","nickname":"测试学生","displayName":"测试学生"}')
  STUDENT_USER_ID=$(echo "$STUDENT_USER" | python3 -c "import sys,json; print(json.load(sys.stdin)['userId'])")
fi
echo "STUDENT_USER_ID=$STUDENT_USER_ID"

# 创建多学科教师（13800002222）
TEACHER_USER_ID=$(curl -s http://localhost:5002/api/admin/users -b /tmp/identity_admin_cookie.txt | \
  python3 -c "import sys,json; d=json.load(sys.stdin); items=d.get('items',d); print(next((u['userId'] for u in items if u.get('phone')=='13800002222'), ''))")

if [ -z "$TEACHER_USER_ID" ]; then
  TEACHER_USER=$(curl -s -X POST http://localhost:5002/api/admin/users/phone \
    -H 'Content-Type: application/json' \
    -b /tmp/identity_admin_cookie.txt \
    -d '{"phone":"13800002222","remark":"teacher","nickname":"多学科测试教师","displayName":"多学科测试教师"}')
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

#### 1.4 注册多学科教师（重点：配置多个学科）
```bash
# 检查 Teacher Portal 的 Admin API Key（应该是 test-admin-key-2026）
# 注册教师，同时配置多个学科：数学(2)、英语(3)、物理(4)
curl -s -X POST http://localhost:5004/api/admin/teachers/by-user \
  -H 'Content-Type: application/json' \
  -H 'X-Admin-Key: test-admin-key-2026' \
  -d "{\"userId\":\"$TEACHER_USER_ID\",\"phone\":\"13800002222\",\"subjects\":[2,3,4],\"username\":\"多学科测试教师\"}" || true
```

---

### 2. 学生上传多条不同学科的错题记录
#### 2.1 学生登录
```bash
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')
STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
```

#### 2.2 上传 3 条不同学科的记录（通过管理员指定方式）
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

#### 2.3 管理员分别为 3 条记录指定不同的学科
```bash
# 记录 1：数学(2)，小学3年级
RECORD_ID1=${RECORD_IDS[0]}
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID1/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\": \"$STUDENT_ID\",\"subject\": 2,\"grade\": 3,\"classification\": 2}"

# 记录 2：英语(3)，小学3年级
RECORD_ID2=${RECORD_IDS[1]}
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID2/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\": \"$STUDENT_ID\",\"subject\": 3,\"grade\": 3,\"classification\": 2}"

# 记录 3：物理(4)，初中1年级
RECORD_ID3=${RECORD_IDS[2]}
curl -s -X POST "http://localhost:5020/api/admin/oss-upload-records/$RECORD_ID3/assign" \
  -H 'X-Admin-API-Key: test-admin-key-2026' \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\": \"$STUDENT_ID\",\"subject\": 4,\"grade\": 7,\"classification\": 2}"

# 验证数据库状态
echo "--- Database verification ---"
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT id, subject, grade, classification FROM image_upload_record WHERE id IN ('$RECORD_ID1', '$RECORD_ID2', '$RECORD_ID3');"
```

---

### 3. 教师登录并测试学科切换功能

#### 3.1 教师登录
```bash
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')
echo "$TEACHER_LOGIN" | python3 -m json.tool
TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")

# 验证教师信息中的 subjects 字段包含多个学科
echo "--- Teacher subjects ---"
echo "$TEACHER_LOGIN" | python3 -c "import sys,json; u=json.load(sys.stdin)['userInfo']; print(f'Subjects: {u.get(\"subjects\")}'); print(f'SubjectsName: {u.get(\"subjectsName\")}')"
```

> **预期结果**：subjects 字段应包含 [2,3,4]

---

#### 3.2 测试：查看全部学科的待审核错题
```bash
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：应能看到全部 3 条不同学科的待审核错题

---

#### 3.3 测试：只查看数学(2)学科的待审核错题
```bash
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=2" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：只看到数学学科的错题（subject=2）

---

#### 3.4 测试：只查看英语(3)学科的待审核错题
```bash
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：只看到英语学科的错题（subject=3）

---

#### 3.5 测试：查看多个学科的待审核错题（数学+物理）
```bash
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=2,4" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：看到数学和物理学科的错题，不包含英语

---

#### 3.6 测试：无权访问的学科不会返回（比如语文1）
```bash
# 测试教师没有权限的学科（语文）
curl -s -X GET "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=1" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

> **预期结果**：返回空列表（教师没有语文学科权限）

---

### 4. 审核部分错题后，测试错题列表的学科切换

#### 4.1 审核数学学科的错题
```bash
# 先获取数学学科的错题详情
curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID1" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

# 获取第一个错题的 ID
MISTAKE_ID1=$(curl -s -X GET "http://localhost:5004/api/mistake/review-detail/$RECORD_ID1" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -c "import sys,json; items=json.load(sys.stdin).get('items',[]); print(items[0]['id'] if items else '')")
echo "MISTAKE_ID1=$MISTAKE_ID1"

# 审核通过
curl -s -X POST "http://localhost:5004/api/mistake/review-item" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"id\": \"$MISTAKE_ID1\",\"reviewStatus\": 2}"

# 完成审核批次
curl -s -X POST "http://localhost:5004/api/mistake/complete-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"sourceUploadId\": \"$RECORD_ID1\"}"
```

---

#### 4.2 测试错题列表的学科切换
```bash
# 查看全部学科的错题列表
echo "--- All subjects mistake list ---"
curl -s -X GET "http://localhost:5004/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=20" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

# 只查看数学学科的错题（只有刚才审核过的数学错题）
echo "--- Math only (2) mistake list ---"
curl -s -X GET "http://localhost:5004/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=20&subject=2" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

# 只查看英语学科的错题（还未审核，应该为空）
echo "--- English only (3) mistake list ---"
curl -s -X GET "http://localhost:5004/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=20&subject=3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool

# 查看多个学科的错题
echo "--- Math + English (2,3) mistake list ---"
curl -s -X GET "http://localhost:5004/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=20&subject=2,3" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

---

## 测试完成！

---

## 验证清单

| # | 测试项 | 预期结果 |
|---|--------|----------|
| 1 | 教师登录时返回的 subjects 字段包含多个学科 | ✅ 应包含 [2,3,4] |
| 2 | 不指定 subjects 参数时，待审核列表显示全部学科的错题 | ✅ 显示 3 条 |
| 3 | 指定 subjects=2 时，只显示数学学科的错题 | ✅ |
| 4 | 指定 subjects=3 时，只显示英语学科的错题 | ✅ |
| 5 | 指定 subjects=2,4 时，显示数学和物理学科的错题 | ✅ |
| 6 | 指定教师没有权限的学科时，返回空列表 | ✅ |
| 7 | 错题列表也支持按学科过滤 | ✅ |
