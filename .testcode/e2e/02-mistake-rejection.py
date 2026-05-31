#!/usr/bin/env python3
import subprocess
import json
import time
import os

def run_cmd(cmd):
    result = subprocess.run(cmd, shell=True, capture_output=True, text=True)
    return result.returncode, result.stdout, result.stderr

def curl_json(method, url, headers=None, data=None):
    cmd = f"curl -s -X {method} {url}"
    if headers:
        for k, v in headers.items():
            cmd += f" -H '{k}: {v}'"
    if data:
        cmd += f" -d '{json.dumps(data)}'"
    code, stdout, stderr = run_cmd(cmd)
    try:
        return json.loads(stdout) if stdout else None
    except:
        return stdout

def psql_query(query):
    cmd = f"psql -h localhost -p 5432 -U phil -d ruoyu_study_student -t -A -c \"{query}\""
    code, stdout, stderr = run_cmd(cmd)
    return stdout.strip()

def psql_mistake_query(query):
    cmd = f"psql -h localhost -p 5432 -U phil -d ruoyu_study_mistake -t -A -c \"{query}\""
    code, stdout, stderr = run_cmd(cmd)
    return stdout.strip()

def grpc_call(method, data):
    cmd = f"grpcurl -plaintext -import-path backend/ruoyu.student/src/Contract/Protos -proto student.proto -d '{json.dumps(data)}' localhost:5005 {method}"
    code, stdout, stderr = run_cmd(cmd)
    try:
        return json.loads(stdout) if stdout else None
    except:
        print(f"GRPC Error: {stderr}")
        return None

print("=== 测试：管理员手动分配流程 ===\n")

# Step 1: 登录获取用户信息
print("1. Admin 登录...")
run_cmd("curl -s -X POST http://localhost:5002/api/admin/session/login -H 'Content-Type: application/json' -d '{\"username\":\"admin\",\"password\":\"Admin@2026\"}' -c /tmp/identity_admin_cookie.txt > /dev/null")

# 获取用户列表
users = curl_json("GET", "http://localhost:5002/api/admin/users", headers={"Cookie": "SESSIONID=" + subprocess.check_output("grep SESSIONID /tmp/identity_admin_cookie.txt | awk '{print $7}'", shell=True, text=True).strip()})
if isinstance(users, dict) and 'items' in users:
    users = users['items']

student_user_id = next((u['userId'] for u in users if u.get('phone') == '13800001111'), None)
teacher_user_id = next((u['userId'] for u in users if u.get('phone') == '13800002222'), None)

print(f"   学生用户ID: {student_user_id}")
print(f"   教师用户ID: {teacher_user_id}")

# 获取学生实体
print("\n2. 获取学生实体...")
students_result = grpc_call("ruoyu.study.student.v1.StudentManagementGrpcService.GetStudentsByIdentityAccountId", {"account_id": student_user_id})
student_id = students_result['students'][0]['id'] if students_result and students_result.get('students') else None
print(f"   学生ID: {student_id}")

# 注册教师（如果需要）
print("\n3. 确保教师已注册...")
curl_json("POST", "http://localhost:5004/api/admin/teachers/by-user", 
          headers={"Content-Type": "application/json", "X-Admin-Key": "test-admin-key-2026"},
          data={"userId": teacher_user_id, "phone": "13800002222", "subjects": [1], "username": "测试教师"})

# 学生登录
print("\n4. 学生登录并上传图片...")
student_login = curl_json("POST", "http://localhost:5003/api/auth/sms-login",
                          headers={"Content-Type": "application/json"},
                          data={"phone": "13800001111", "code": "666666"})
student_token = student_login['accessToken']
print(f"   学生登录成功")

# 上传分片
part_result = subprocess.run(
    f"curl -s -X POST http://localhost:5003/api/image/upload-part -H 'Authorization: Bearer {student_token}' -F 'file=@{os.path.expanduser('.testcode/fixtures/test_image.png')};type=image/png'",
    shell=True, capture_output=True, text=True
)
part_data = json.loads(part_result.stdout)
part_id = part_data['partId']
print(f"   分片上传成功，part_id: {part_id}")

# 提交上传
upload_result = curl_json("POST", "http://localhost:5003/api/image/upload",
                          headers={"Content-Type": "application/json", "Authorization": f"Bearer {student_token}"},
                          data={"studentId": student_id, "partIds": [part_id]})
upload_record_id = upload_result['uploadRecordId']
print(f"   上传记录ID: {upload_record_id}")

time.sleep(3)

# 验证记录状态
print("\n5. 验证上传记录状态...")
record_info = psql_query(f"SELECT id, status, classification, subject, grade FROM image_upload_record WHERE id = '{upload_record_id}';")
print(f"   记录信息: {record_info}")

# 管理员手动分配
print("\n6. 管理员手动分配为错题...")
assign_result = curl_json("POST", f"http://localhost:5020/api/admin/oss-upload-records/{upload_record_id}/assign",
                          headers={"Content-Type": "application/json", "X-Admin-API-Key": "test-admin-key-2026"},
                          data={"studentId": student_id, "subject": 1, "grade": 7, "classification": 2})
print(f"   分配结果: {assign_result}")

time.sleep(2)

# 再次验证记录状态
print("\n7. 验证记录更新后的状态...")
record_info = psql_query(f"SELECT id, status, classification, subject, grade FROM image_upload_record WHERE id = '{upload_record_id}';")
print(f"   记录信息: {record_info}")

# 教师登录
print("\n8. 教师登录...")
teacher_login = curl_json("POST", "http://localhost:5004/api/auth/sms-login",
                          headers={"Content-Type": "application/json"},
                          data={"phone": "13800002222", "code": "666666"})
teacher_token = teacher_login['accessToken']
print(f"   教师登录成功")

# 查看待审核错题
print("\n9. 查看待审核错题...")
pending_reviews = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20",
                            headers={"Authorization": f"Bearer {teacher_token}"})
print(f"   待审核错题: {json.dumps(pending_reviews, indent=2, ensure_ascii=False)}")

# 查看审核详情
print("\n10. 查看错题审核详情...")
review_detail = curl_json("GET", f"http://localhost:5004/api/mistake/review-detail/{upload_record_id}",
                          headers={"Authorization": f"Bearer {teacher_token}"})
print(f"   审核详情: {json.dumps(review_detail, indent=2, ensure_ascii=False)}")

# 获取错题ID
mistake_items = review_detail.get('items', []) if isinstance(review_detail, dict) else []
if mistake_items:
    mistake_item_id = mistake_items[0]['id']
    print(f"\n11. 审核错题通过 (ID: {mistake_item_id})...")
    review_result = curl_json("POST", "http://localhost:5004/api/mistake/review-item",
                              headers={"Content-Type": "application/json", "Authorization": f"Bearer {teacher_token}"},
                              data={"id": mistake_item_id, "reviewStatus": 2})
    print(f"   审核结果: {review_result}")
    
    print("\n12. 完成审核...")
    complete_result = curl_json("POST", "http://localhost:5004/api/mistake/complete-review",
                                headers={"Content-Type": "application/json", "Authorization": f"Bearer {teacher_token}"},
                                data={"sourceUploadId": upload_record_id})
    print(f"   完成结果: {complete_result}")

    time.sleep(2)
    
    print("\n13. 验证记录已锁定，用户无法删除...")
    delete_result = curl_json("DELETE", f"http://localhost:5003/api/upload-record/{upload_record_id}?studentId={student_id}",
                              headers={"Authorization": f"Bearer {student_token}"})
    print(f"   删除结果: {delete_result}")
    
    record_count = psql_query(f"SELECT COUNT(*) FROM image_upload_record WHERE id = '{upload_record_id}';")
    print(f"   记录数量: {record_count} (期望: 1)")

print("\n=== 测试完成！===")
