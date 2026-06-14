# E2E Test: Upload Image → Convert to Mistake

## Overview

This document describes the end-to-end test flow for the "User uploads image → Teacher converts to mistake" workflow. Follow these steps to verify the entire pipeline works correctly.

## Prerequisites

### 1. PostgreSQL

PostgreSQL 15 must be running on localhost:5432.

```bash
pg_isready -h localhost -p 5432

# If not running:
brew services start postgresql@15

# Create databases if they don't exist:
createdb -h localhost -p 5432 -U phil quantumzhou_identity 2>/dev/null || true
createdb -h localhost -p 5432 -U phil ruoyu_study_student 2>/dev/null || true
createdb -h localhost -p 5432 -U phil ruoyu_study_mistake 2>/dev/null || true
```

### 2. .NET Runtime

The system needs .NET 8.0 runtime (or .NET 10 with `--roll-forward LatestMajor`).

```bash
dotnet --list-runtimes
```

### 3. grpcurl

Required for calling Student gRPC service.

```bash
brew install grpcurl
```

## Service Ports

| Service | Port(s) | Directory |
|---------|---------|-----------|
| MockS3 | 8333 | `tests/integration/src/Ruoyu.Study.MockS3Server/` |
| Identity gRPC | 5001 | `src/services/QuantumZhou.Identity/backend/Host/` |
| Identity HTTP | 5002 | `src/services/QuantumZhou.Identity/backend/Host/` |
| User Portal | 5003 | `user_portal/backend/` |
| Teacher Portal | 5004 | `teacher_portal/backend/` |
| Student gRPC | 5005 | `src/services/ruoyu.student/src/Host/` |
| Mistake gRPC | 5006 | `src/services/ruoyu.mistake/src/Host/` |
| Mistake HTTP | 5007 | `src/services/ruoyu.mistake/src/Host/` |

## Step 0: Data Cleanup (Run Before Each Test)

**This step must be executed before every test run to ensure a clean state.**

### 0.1 Clean Databases

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "
DELETE FROM process_log;
DELETE FROM mistake_practice;
DELETE FROM mistake_item;
"

psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "
DELETE FROM image_fingerprint;
DELETE FROM image_upload_record;
DELETE FROM student_profile;
"
```

### 0.2 Clean OSS (MockS3)

```bash
# Delete all objects in the ruoyu-study bucket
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

# Verify bucket is empty
OBJECT_COUNT=$(curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
print(sum(1 for _ in root.findall('Contents')))
")
echo "OSS objects remaining: $OBJECT_COUNT (expected: 0)"
```

### 0.3 Verify Clean State

```bash
echo "=== Mistake DB ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -c "SELECT COUNT(*) AS mistake_items FROM mistake_item;"

echo "=== Student DB ==="
psql -h localhost -p 5432 -U phil -d ruoyu_study_student -c "SELECT COUNT(*) AS upload_records FROM image_upload_record; SELECT COUNT(*) AS students FROM student_profile;"

echo "=== OSS ==="
curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'Objects: {count} (expected: 0)')
"
```

**All counts must be 0 before proceeding.**

## Step 1: Start All Services

Start each service in a separate terminal. Use `--roll-forward LatestMajor` if only .NET 10 runtime is available.

```bash
# Terminal 1: MockS3
cd tests/integration/src/Ruoyu.Study.MockS3Server && dotnet run

# Terminal 2: Identity
cd src/services/QuantumZhou.Identity/backend/Host && dotnet run --roll-forward LatestMajor

# Terminal 3: Student
cd src/services/ruoyu.student/src/Host && dotnet run --roll-forward LatestMajor

# Terminal 4: Mistake (use --no-launch-profile to use configured ports 5006/5007)
cd src/services/ruoyu.mistake/src/Host && dotnet run --roll-forward LatestMajor --no-launch-profile

# Terminal 5: User Portal
cd user_portal/backend && dotnet run --roll-forward LatestMajor

# Terminal 6: Teacher Portal
cd teacher_portal/backend && dotnet run --roll-forward LatestMajor
```

Verify all services are running:

```bash
lsof -iTCP -sTCP:LISTEN -P | grep -E ':(8333|5001|5002|5003|5004|5005|5006|5007) '
```

Expected: All 8 ports should be in LISTEN state.

## Step 2: Admin Login & Account Setup

### 2.1 Admin Login

```bash
curl -s -X POST http://localhost:5002/api/admin/session/login \
  -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"$ADMIN_BOOTSTRAP_PASSWORD"}' \
  -c /tmp/identity_admin_cookie.txt
```

Expected: `{"accountId":"...","username":"admin","isAuthenticated":true,...}`

### 2.2 Create Student User (Phone-based)

```bash
# Check if student user already exists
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
```

Record the `userId`.

### 2.3 Create Teacher User (Phone-based)

```bash
# Check if teacher user already exists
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

## Step 3: Create Student Entity & Link to User

```bash
STUDENT_RESULT=$(grpcurl -plaintext \
  -import-path src/services/ruoyu.student/src/Contract/Protos \
  -proto student.proto \
  -d "{\"name\":\"测试学生\",\"grade\":\"GRADE_PRIMARY_3\",\"identityAccountIds\":[\"$STUDENT_USER_ID\"]}" \
  localhost:5005 ruoyu.study.student.v1.StudentManagementGrpcService/CreateStudent)
echo "$STUDENT_RESULT"
STUDENT_ID=$(echo "$STUDENT_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['id'])")
echo "STUDENT_ID=$STUDENT_ID"
```

Record the student `id`.

## Step 4: Register Teacher & Configure Identity App

### 4.1 Register Teacher in Teacher Portal

Teacher Portal requires an Admin API Key. Check `teacher_portal/backend/appsettings.json`:

```json
"Admin": {
  "ApiKey": "test-admin-key-2026"
}
```

If `ApiKey` is empty, set it to a non-empty value and restart Teacher Portal.

```bash
# Register teacher (returns error if already registered, which is fine)
curl -s -X POST http://localhost:5004/api/admin/teachers/by-user \
  -H 'Content-Type: application/json' \
  -H 'X-Admin-Key: test-admin-key-2026' \
  -d "{\"userId\":\"$TEACHER_USER_ID\",\"phone\":\"13800002222\",\"subjects\":[3],\"username\":\"测试教师\"}" || true
```

Subjects: 1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治.

### 4.2 Configure Identity App Callback & Activation

```bash
curl -s http://localhost:5002/api/admin/apps -b /tmp/identity_admin_cookie.txt | python3 -m json.tool
```

If the `teacher_portal` App exists but `isActive` is `false`, or `callbackUrl` is empty:

```bash
curl -s -X PUT http://localhost:5002/api/admin/apps/<TEACHER_APP_ID>/callback \
  -H 'Content-Type: application/json' \
  -b /tmp/identity_admin_cookie.txt \
  -d '{"callbackUrl":"http://localhost:5004/api/auth/callback","isActive":true,"ttlSeconds":-1}'
```

If no App exists for teacher_portal, create one:

```bash
curl -s -X POST http://localhost:5002/api/admin/apps \
  -H 'Content-Type: application/json' \
  -b /tmp/identity_admin_cookie.txt \
  -d '{"appName":"teacher_portal"}'
```

Then set the callback URL as above, and update `teacher_portal/backend/appsettings.json` with the returned `appId` and `appSecret`.

## Step 5: Verify Logins

### 5.1 Student Login (User Portal)

```bash
STUDENT_LOGIN=$(curl -s -X POST http://localhost:5003/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800001111","code":"666666"}')
echo "$STUDENT_LOGIN" | python3 -m json.tool
STUDENT_TOKEN=$(echo "$STUDENT_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
```

Expected: `success: true`, `hasStudent: true`.

**Important**: SMS bypass code is `666666` (hardcoded in Identity service for development).

### 5.2 Teacher Login (Teacher Portal)

```bash
TEACHER_LOGIN=$(curl -s -X POST http://localhost:5004/api/auth/sms-login \
  -H 'Content-Type: application/json' \
  -d '{"phone":"13800002222","code":"666666"}')
echo "$TEACHER_LOGIN" | python3 -m json.tool
TEACHER_TOKEN=$(echo "$TEACHER_LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
```

Expected: `success: true`, `isTeacher: true`, subjects list contains [3] (English).

## Step 6: Upload Image (Student)

### 6.1 Upload Part (Stage the image)

```bash
PART_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -F "file=@tests/integration/fixtures/test_image.png;type=image/png")
echo "$PART_RESULT"
PART_ID=$(echo "$PART_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['partId'])")
```

Expected: `{"partId":"...","ossPath":"staging/.../upload.jpg","size":...}`

### 6.2 Verify Staging Image is in Uploads Prefix (NOT Mistakes)

**CRITICAL CHECK**: After `upload-part`, the staging image MUST be under `uploads/staging/`, NOT `mistakes/staging/`.

```bash
echo "=== uploads/staging ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads/staging" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
for key in root.findall('Contents'):
    k = key.find('Key')
    if k is not None:
        print(f'  {k.text}')
"

echo "=== mistakes/staging (should be empty) ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes/staging" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'  Objects: {count} (expected: 0)')
"
```

**Verification Point**: Staging image is in `uploads/staging/`. If it appears in `mistakes/staging/`, the `ImageController.cs` bucket bug is present (see Common Issues).

### 6.3 Commit Upload

```bash
UPLOAD_RESULT=$(curl -s -X POST http://localhost:5003/api/image/upload \
  -H "Authorization: Bearer $STUDENT_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"partIds\":[\"$PART_ID\"]}")
echo "$UPLOAD_RESULT"
UPLOAD_RECORD_ID=$(echo "$UPLOAD_RESULT" | python3 -c "import sys,json; print(json.load(sys.stdin)['uploadRecordId'])")
echo "UPLOAD_RECORD_ID=$UPLOAD_RECORD_ID"
```

Expected: `{"success":true,"message":"上传成功","uploadRecordId":"...","imageCount":1}`

## Step 7: Verify Upload Record (Student Portal)

### 7.1 Check Upload Record List

```bash
curl -s "http://localhost:5003/api/upload-record/list?studentId=$STUDENT_ID&page=1&pageSize=10" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -m json.tool
```

**Verification Points**:
- `total` >= 1
- Record `status` is "completed"
- `imageUrl` path starts with `uploads/` (NOT `mistakes/`)
- `imageCount` = 1

### 7.2 Verify Image in OSS (Uploads bucket only)

```bash
echo "=== uploads/ prefix ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
for key in root.findall('Contents'):
    k = key.find('Key')
    s = key.find('Size')
    if k is not None:
        print(f'  {k.text} ({s.text if s is not None else \"?\"} bytes)')
"

echo "=== mistakes/ prefix (should be empty) ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'  Objects: {count} (expected: 0)')
"
```

**Verification Points**:
- Image exists under `uploads/` prefix
- NO objects under `mistakes/` prefix at this stage

### 7.3 Verify Student DB - Image path is uploads/

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student \
  -c "SELECT id, student_id, status, image_paths FROM image_upload_record;"
```

**Verification Point**: `image_paths` should contain paths starting with `uploads/` (NOT `mistakes/`).

### 7.4 Verify Image Display via User Portal

```bash
# Get the image path from the upload record
IMAGE_PATH=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A \
  -c "SELECT image_paths->0 FROM image_upload_record WHERE id = '$UPLOAD_RECORD_ID';" | tr -d '"')
echo "Image path: $IMAGE_PATH"

ENCODED_PATH=$(python3 -c "import urllib.parse; print(urllib.parse.quote('$IMAGE_PATH', safe=''))")
curl -s -o /dev/null -w "HTTP %{http_code}, Size: %{size_download}, Type: %{content_type}" \
  "http://localhost:5003/api/image?path=$ENCODED_PATH"
```

**Verification Point**: HTTP 200, size > 0.

## Step 8: Convert Upload to Mistake (Teacher Portal)

### 8.1 Convert to Mistake

```bash
curl -s -X POST "http://localhost:5004/api/upload-record/$UPLOAD_RECORD_ID/convert-to-mistake" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"studentId\":\"$STUDENT_ID\",\"subject\":3,\"grade\":3}"
```

Expected: `{"success":true,"message":"转错题成功","createdItemCount":1}`

Subject values: 1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治.
Grade values: 1-6=小学1-6年级, 7-9=初中1-3年级, 10-12=高中1-3年级.

### 8.2 Verify Mistake Item Created with uploads/ Paths (Before Review)

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake \
  -c "SELECT id, source_upload_id, review_status, source_regions FROM mistake_item;"
```

**Verification Point**: At this stage, `source_regions` should still contain `uploads/` paths (migration has not happened yet). `review_status` = 1 (PendingReview).

### 8.3 Review (Confirm) the Mistake Item

```bash
# Get mistake ID from database (teacher portal list may return empty due to query filters)
MISTAKE_ID=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -t -A \
  -c "SELECT id FROM mistake_item WHERE source_upload_id = '$UPLOAD_RECORD_ID';")
echo "MISTAKE_ID=$MISTAKE_ID"

curl -s -X POST "http://localhost:5004/api/mistake/review-item" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"id\":\"$MISTAKE_ID\",\"reviewStatus\":2,\"reviewComment\":\"确认错题\"}"
```

Expected: `{"success":true,"message":""}`

reviewStatus: 2=Confirmed, 3=Rejected.

### 8.4 Complete Upload Review (Triggers Image Migration)

```bash
curl -s -X POST "http://localhost:5004/api/mistake/complete-review" \
  -H "Authorization: Bearer $TEACHER_TOKEN" \
  -H 'Content-Type: application/json' \
  -d "{\"sourceUploadId\":\"$UPLOAD_RECORD_ID\"}"
```

Expected: `{"success":true,"message":""}`

**This step triggers:**
1. Image migration from `uploads/` to `mistakes/` in OSS
2. Database path update from `uploads/` to `mistakes/` in mistake_item.source_regions
3. Upload record is deleted from Student DB

## Step 9: Verify Image Migration (CRITICAL)

### 9.1 OSS - Image should now be in mistakes/ prefix

```bash
echo "=== mistakes/ prefix ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=mistakes" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
for key in root.findall('Contents'):
    k = key.find('Key')
    s = key.find('Size')
    if k is not None:
        print(f'  {k.text} ({s.text if s is not None else \"?\"} bytes)')
"

echo "=== uploads/ prefix (should be empty) ==="
curl -s "http://localhost:8333/ruoyu-study?prefix=uploads" | python3 -c "
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.stdin)
root = tree.getroot()
count = sum(1 for _ in root.findall('Contents'))
print(f'  Objects: {count} (expected: 0)')
"
```

**Verification Points**:
- ✅ Image exists under `mistakes/` prefix
- ✅ NO image under `uploads/` prefix (original was deleted after migration)

### 9.2 Mistake DB - Image paths updated to mistakes/

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake \
  -c "SELECT id, source_upload_id, review_status, source_regions FROM mistake_item;"
```

**Verification Point**: `source_regions` MUST contain paths starting with `mistakes/` (NOT `uploads/`). If paths still start with `uploads/`, the migration failed.

### 9.3 Student DB - Upload record should be deleted

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student \
  -c "SELECT COUNT(*) AS remaining_records FROM image_upload_record WHERE id = '$UPLOAD_RECORD_ID';"
```

**Verification Point**: Count should be 0 (upload record deleted after review).

## Step 10: Verify Mistake Display on Both Portals

### 10.1 Student Portal - Mistake List

```bash
curl -s "http://localhost:5003/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=10" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -m json.tool
```

**Verification Points**:
- `success: true`, `total` >= 1
- `subjectName` = "英语"
- `gradeName` = "三年级"
- `imageUrl` path starts with `mistakes/` (NOT `uploads/`)
- `thumbnailUrl` path starts with `mistakes/`

### 10.2 Teacher Portal - Mistake List

```bash
curl -s "http://localhost:5004/api/mistake/list?studentId=$STUDENT_ID&page=1&pageSize=10" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

**Verification Points**:
- `success: true`, `total` >= 1
- `subjectName` = "英语"
- `gradeName` = "三年级"
- `thumbnailUrl` path starts with `mistakes/`

### 10.3 Student Portal - Mistake Detail

```bash
curl -s "http://localhost:5003/api/mistake/$MISTAKE_ID" \
  -H "Authorization: Bearer $STUDENT_TOKEN" | python3 -m json.tool
```

**Verification Points**:
- `statusName` = "已确认"
- `imageUrls` paths start with `mistakes/`
- `thumbnailUrls` paths start with `mistakes/`

### 10.4 Teacher Portal - Mistake Detail

```bash
curl -s "http://localhost:5004/api/mistake/$MISTAKE_ID" \
  -H "Authorization: Bearer $TEACHER_TOKEN" | python3 -m json.tool
```

**Verification Points**:
- `reviewStatusName` = "已确认"
- `sourceRegions[0].sourceImagePath` starts with `mistakes/`

### 10.5 Image Display - Student Portal (API on port 5003)

```bash
MISTAKE_IMAGE_PATH=$(psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -t -A \
  -c "SELECT source_regions->0->>'sourceImagePath' FROM mistake_item WHERE id = '$MISTAKE_ID';")
echo "Mistake image path: $MISTAKE_IMAGE_PATH"

ENCODED_MISTAKE_PATH=$(python3 -c "import urllib.parse; print(urllib.parse.quote('$MISTAKE_IMAGE_PATH', safe=''))")

echo "Student Portal (5003):"
curl -s -o /dev/null -w "HTTP %{http_code}, Size: %{size_download}, Type: %{content_type}" \
  "http://localhost:5003/api/image?path=$ENCODED_MISTAKE_PATH"
```

**Verification Point**: HTTP 200, size > 0, content_type = image/jpeg.

### 10.6 Image Display - Teacher Portal (API on port 5004)

```bash
echo "Teacher Portal (5004):"
curl -s -o /dev/null -w "HTTP %{http_code}, Size: %{size_download}, Type: %{content_type}" \
  "http://localhost:5004/api/image?path=$ENCODED_MISTAKE_PATH"
```

**Verification Point**: HTTP 200, size > 0, content_type = image/jpeg.

**CRITICAL**: Both portals use different API base URLs (5003 vs 5004) but share the same OSS backend. Both must be able to display the image.

## Step 11: Verify Upload Record No Longer Exists in Student DB

```bash
psql -h localhost -p 5432 -U phil -d ruoyu_study_student \
  -c "SELECT COUNT(*) AS remaining_records FROM image_upload_record WHERE id = '$UPLOAD_RECORD_ID';"
```

**Verification Point**: Count should be 0 (upload record was deleted after complete-review).

## Complete Verification Checklist

| # | Check | Expected |
|---|-------|----------|
| 1 | Staging image after upload-part is in `uploads/staging/` | ✅ NOT `mistakes/staging/` |
| 2 | Final uploaded image is in `uploads/` prefix in OSS | ✅ |
| 3 | No image in `mistakes/` prefix before teacher review | ✅ |
| 4 | Student DB `image_paths` starts with `uploads/` | ✅ |
| 5 | Image displays correctly via User Portal (5003) | ✅ HTTP 200 |
| 6 | After complete-review, image moved to `mistakes/` in OSS | ✅ |
| 7 | After complete-review, no image in `uploads/` in OSS | ✅ |
| 8 | Mistake DB `source_regions` paths start with `mistakes/` | ✅ NOT `uploads/` |
| 9 | Upload record deleted from Student DB after review | ✅ |
| 10 | Upload record no longer exists in Student DB | ✅ |
| 11 | Student Portal mistake list shows mistake with `mistakes/` paths | ✅ |
| 12 | Teacher Portal mistake list shows mistake with `mistakes/` paths | ✅ |
| 13 | Student Portal mistake detail shows `mistakes/` imageUrls | ✅ |
| 14 | Teacher Portal mistake detail shows `mistakes/` sourceImagePath | ✅ |
| 15 | Image displays correctly via Student Portal (5003) | ✅ HTTP 200 |
| 16 | Image displays correctly via Teacher Portal (5004) | ✅ HTTP 200 |

## Key Test Data Reference

### Test Accounts

| Role | Phone | SMS Code | Identity UserId | Student/Teacher ID |
|------|-------|----------|-----------------|-------------------|
| Student | 13800001111 | 666666 | (from Step 2.2) | (from Step 3) |
| Teacher | 13800002222 | 666666 | (from Step 2.3) | N/A |
| Admin | admin/$ADMIN_BOOTSTRAP_PASSWORD | N/A | (bootstrap) | N/A |

### Identity App Registration

| App | AppId | AppSecret | Callback URL |
|-----|-------|-----------|-------------|
| teacher_portal | (from admin API) | (from admin API) | http://localhost:5004/api/auth/callback |
| user_portal | (from admin API) | (from admin API) | (empty) |

### Teacher Portal Admin API Key

Value: `test-admin-key-2026` (configured in `teacher_portal/backend/appsettings.json`)

### OSS Configuration

| Setting | Value |
|---------|-------|
| Endpoint | localhost:8333 |
| AccessKey | mock_access_key |
| SecretKey | mock_secret_key |
| BucketName | ruoyu-study |
| Upload prefix | `uploads/` |
| Mistake prefix | `mistakes/` |

### Subject & Grade Enums

**Subject**: 1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治

**Grade**: 1-6=小学1-6年级, 7-9=初中1-3年级, 10-12=高中1-3年级

### Upload Status

0=Unspecified, 1=Pending, 2=Processing, 3=Completed, 4=Failed, 5=Returned

### Review Status

1=PendingReview, 2=Confirmed, 3=Rejected

## Common Issues & Fixes

### Issue: Staging images appear in `mistakes/staging/` instead of `uploads/staging/`

**Cause**: User Portal `ImageController.cs` has two bugs:
1. `upload-part` endpoint (line 65) uses `OssBucket.Mistakes` instead of `OssBucket.Uploads`
2. `upload` endpoint (line 114) hardcodes `"mistakes/staging/"` instead of `"uploads/staging/"`

**Fix**: In `user_portal/backend/Controllers/ImageController.cs`:
- Line 65: Change `CommonOssBucket.Mistakes` to `CommonOssBucket.Uploads`
- Line 114: Change `$"mistakes/staging/{partId}/upload.jpg"` to `$"uploads/staging/{partId}/upload.jpg"`

### Issue: After complete-review, mistake DB paths still show `uploads/` instead of `mistakes/`

**Cause**: The `CompleteUploadReview` in `MistakeServiceImpl.cs` calls `MoveOssObject` via Student gRPC to copy the image from `uploads/` to `mistakes/` and then updates the database. If the gRPC call fails, the path won't be updated.

**Debug**: Check Mistake service logs for "Failed to migrate image" or "Error migrating image" messages.

**Fix**: Ensure Student gRPC service (port 5005) is running and accessible from Mistake service. Check `src/services/ruoyu.mistake/src/Host/appsettings.json`:
- `StudentManagementService.Address` should be `http://localhost:5005`

### Issue: After complete-review, original image still exists in `uploads/` in OSS

**Cause**: The `MoveOssObject` in Student service copies the image first, then deletes the source. If the delete fails, both copies will exist.

**Fix**: Check Student service logs for delete failures. Manually clean up orphan files in `uploads/`.

### Issue: "App is disabled" on Teacher Login

**Cause**: The teacher_portal App in Identity is not active.

**Fix**:
```bash
curl -s -X PUT http://localhost:5002/api/admin/apps/<APP_ID>/callback \
  -H 'Content-Type: application/json' \
  -b /tmp/identity_admin_cookie.txt \
  -d '{"callbackUrl":"http://localhost:5004/api/auth/callback","isActive":true,"ttlSeconds":-1}'
```

### Issue: "教师权限验证失败" on Teacher Login

**Cause**: Identity cannot call the Teacher Portal callback URL.

**Fix**: Ensure the callback URL is set correctly and Teacher Portal is running.

### Issue: Mistake Service 502 Bad Gateway

**Cause**: Mistake service cannot connect to Student service.

**Fix**: Check `src/services/ruoyu.mistake/src/Host/appsettings.json`:
- `StudentService.Address` should be `http://localhost:5005`
- `StudentManagementService.Address` should be `http://localhost:5005`

### Issue: PostgreSQL jsonb type mismatch

**Cause**: EF Core tries to write JSON as text to jsonb column.

**Fix**: Ensure `MistakeDbContext.cs` has `.HasColumnType("jsonb")` for `SourceRegions` and `ImagePaths` properties.

### Issue: Teacher Portal SQLite "unable to open database file"

**Cause**: The `data/sqlite/` directory doesn't exist.

**Fix**:
```bash
mkdir -p teacher_portal/backend/data/sqlite
```

### Issue: .NET 8.0 runtime not found

**Cause**: System only has .NET 10 runtime.

**Fix**: Use `--roll-forward LatestMajor` flag with `dotnet run`.

### Issue: Mistake service port conflict with launchSettings

**Cause**: launchSettings.json configures port 5136, but Program.cs configures 5006/5007.

**Fix**: Use `--no-launch-profile` flag when starting Mistake service:
```bash
cd src/services/ruoyu.mistake/src/Host && dotnet run --roll-forward LatestMajor --no-launch-profile
```
