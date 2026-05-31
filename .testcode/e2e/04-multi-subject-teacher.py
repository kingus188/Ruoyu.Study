#!/usr/bin/env python3
import subprocess
import json
import time
import os
import sys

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
        print(f"  [WARN: {stderr}")
        return stdout

def psql_student_query(query):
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
        print(f"  GRPC Error: {stderr}")
        return None

def clean_oss():
    # 获取所有对象并删除
    cmd = """curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET
import os
import sys
tree = ET.parse(sys.stdin)
root = tree.getroot()
keys = [k.find('Key').text for k in root.findall('Contents') if k.find('Key') is not None]
for key in keys:
    os.system(f'curl -s -X DELETE \"http://localhost:8333/ruoyu-study/{key}\" > /dev/null')
"
"""
    run_cmd(cmd)

print("=== 多学科教师 e2e 测试 ===\n")

# Step 0: 清理数据
print("Step 0: 清理数据...")
clean_oss()

# 清理数据库
psql_student_query("DELETE FROM image_fingerprint;")
psql_student_query("DELETE FROM image_upload_record;")
psql_student_query("DELETE FROM student_profile;")
psql_mistake_query("DELETE FROM mistake_practice;")
psql_mistake_query("DELETE FROM mistake_item;")
psql_mistake_query("DELETE FROM process_log;")

time.sleep(1)
print("✅ 数据清理完成")

# Step 1: 登录获取用户信息
print("\nStep 1: Admin 登录...")
run_cmd("curl -s -X POST http://localhost:5002/api/admin/session/login -H 'Content-Type: application/json' -d '{\"username\":\"admin\",\"password\":\"Admin@2026\"}' -c /tmp/identity_admin_cookie.txt > /dev/null")

# 获取用户列表
users = curl_json("GET", "http://localhost:5002/api/admin/users", headers={"Cookie": "SESSIONID=" + subprocess.check_output("grep SESSIONID /tmp/identity_admin_cookie.txt | awk '{print $7}'", shell=True, text=True).strip()})
if isinstance(users, dict) and 'items' in users:
    users = users['items']

student_user_id = next((u['userId'] for u in users if u.get('phone') == '13800001111'), None)
teacher_user_id = next((u['userId'] for u in users if u.get('phone') == '13800002222'), None)

# 如果用户不存在，创建
if not student_user_id:
    print("  创建学生用户...")
    new_student = curl_json("POST", "http://localhost:5002/api/admin/users/phone",
                          headers={"Cookie": "SESSIONID=" + subprocess.check_output("grep SESSIONID /tmp/identity_admin_cookie.txt | awk '{print $7}'", shell=True, text=True).strip(), "Content-Type": "application/json"},
                          data={"phone": "13800001111", "remark": "student", "nickname": "测试学生", "displayName": "测试学生"})
    student_user_id = new_student['userId'] if new_student and isinstance(new_student, dict) else None

if not teacher_user_id:
    print("  创建教师用户...")
    new_teacher = curl_json("POST", "http://localhost:5002/api/admin/users/phone",
                          headers={"Cookie": "SESSIONID=" + subprocess.check_output("grep SESSIONID /tmp/identity_admin_cookie.txt | awk '{print $7}'", shell=True, text=True).strip(), "Content-Type": "application/json"},
                          data={"phone": "13800002222", "remark": "teacher", "nickname": "多学科测试教师", "displayName": "多学科测试教师"})
    teacher_user_id = new_teacher['userId'] if new_teacher and isinstance(new_teacher, dict) else None

print(f"  学生用户ID: {student_user_id}")
print(f"  教师用户ID: {teacher_user_id}")

# Step 2: 获取学生实体
print("\nStep 2: 获取学生实体...")
students_result = grpc_call("ruoyu.study.student.v1.StudentManagementGrpcService.GetStudentsByIdentityAccountId", {"account_id": student_user_id})
student_id = None
if students_result and students_result.get('students'):
    student_id = students_result['students'][0]['id']
else:
    print("  创建学生不存在，创建新学生...")
    create_result = grpc_call("ruoyu.study.student.v1.StudentManagementGrpcService.CreateStudent", 
                           {"name": "测试学生", "grade": "GRADE_PRIMARY_3", "identity_account_ids": [student_user_id]})
    if create_result:
        student_id = create_result['id']

print(f"  学生ID: {student_id}")

# Step 3: 注册教师（配置多个学科）
print("\nStep 3: 注册教师（配置多个学科：数学(2)、英语(3)、物理(4)）...")
teacher_register_result = curl_json("POST", "http://localhost:5004/api/admin/teachers/by-user",
                              headers={"Content-Type": "application/json", "X-Admin-Key": "test-admin-key-2026"},
                              data={"userId": teacher_user_id, "phone": "13800002222", "subjects": [2, 3, 4], "username": "多学科测试教师"})
print("  注册结果:", json.dumps(teacher_register_result, ensure_ascii=False))

# Step 4: 学生登录并上传 3 条记录（不同学科）
print("\nStep 4: 学生登录...")
student_login = curl_json("POST", "http://localhost:5003/api/auth/sms-login",
                          headers={"Content-Type": "application/json"},
                          data={"phone": "13800001111", "code": "666666"})
if not student_login or not student_login.get('accessToken'):
    print(f"❌ 学生登录失败")
    print(json.dumps(student_login, ensure_ascii=False))
    sys.exit(1)
student_token = student_login['accessToken']
print(f"  学生登录成功")

upload_record_ids = []

print("\nStep 5: 学生上传 3 条不同学科的记录...")
subjects = [2, 3, 4]
grades = [3, 3, 7]

for i in range(3):
    print(f"\n  上传记录 {i+1}...")
    
    part_result = subprocess.run(
        f"curl -s -X POST http://localhost:5003/api/image/upload-part -H 'Authorization: Bearer {student_token}' -F 'file=@{os.path.expanduser('.testcode/fixtures/test_image.png')};type=image/png'",
        shell=True, capture_output=True, text=True
    )
    try:
        part_data = json.loads(part_result.stdout)
        part_id = part_data['partId']
        print(f"  分片ID: {part_id}")
        
        upload_result = curl_json("POST", "http://localhost:5003/api/image/upload",
                                  headers={"Content-Type": "application/json", "Authorization": f"Bearer {student_token}"},
                                  data={"studentId": student_id, "partIds": [part_id]})
        upload_record_id = upload_result['uploadRecordId']
        upload_record_ids.append(upload_record_id)
        print(f"  记录ID: {upload_record_id}")
        
    except Exception as e:
        print(f"  上传失败: {e}")
        print(part_result.stderr)

time.sleep(4)

print(f"\n✅ 成功上传 {len(upload_record_ids)} 条记录")

# Step 6: 管理员分别为 3 条记录分配不同学科
print("\nStep 6: 管理员为 3 条记录分配学科...")

for i in range(3):
    record_id = upload_record_ids[i]
    subject = subjects[i]
    grade = grades[i]
    print(f"  记录 {record_id} 分配为科目 {subject}, 年级 {grade}")
    
    assign_result = curl_json("POST", f"http://localhost:5020/api/admin/oss-upload-records/{record_id}/assign",
                            headers={"Content-Type": "application/json", "X-Admin-API-Key": "test-admin-key-2026"},
                            data={"studentId": student_id, "subject": subject, "grade": grade, "classification": 2})
    print("  分配结果:", assign_result)

time.sleep(2)

# Step 7: 教师登录
print("\nStep 7: 教师登录...")
teacher_login = curl_json("POST", "http://localhost:5004/api/auth/sms-login",
                         headers={"Content-Type": "application/json"},
                         data={"phone": "13800002222", "code": "666666"})

print("  登录结果:", json.dumps(teacher_login, ensure_ascii=False))
teacher_token = teacher_login['accessToken']

# 检查返回的教师信息中的学科
teacher_info = teacher_login.get('userInfo')
if teacher_info:
    print("  教师科目:", teacher_info.get('subjects'))
    print("  科目名称:", teacher_info.get('subjectsName'))

print(f"  教师登录成功")

# Step 8: 测试科目筛选功能
print("\n=== Step 8: 测试科目筛选功能 ===")

# 1. 查看全部学科的待审核错题
print("\n1. 查看全部学科的待审核错题...")
pending_all = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20",
                      headers={"Authorization": f"Bearer {teacher_token}"})
print("  结果:", json.dumps(pending_all, indent=2, ensure_ascii=False))
total_all = pending_all.get('total', 0)
print(f"  总数: {total_all}")
print(f"✅ 期望: 3")

# 2. 仅数学
print("\n2. 仅查看数学(2)...")
pending_math = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=2",
                       headers={"Authorization": f"Bearer {teacher_token}"})
total_math = pending_math.get('total', 0)
print(f"  总数: {total_math}")
print(f"✅ 期望: 1")
print("  内容:", json.dumps(pending_math, indent=2, ensure_ascii=False))

# 3. 仅英语(3)
print("\n3. 仅查看英语(3)...")
pending_english = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=3",
                        headers={"Authorization": f"Bearer {teacher_token}"})
total_english = pending_english.get('total', 0)
print(f"  总数: {total_english}")
print(f"✅ 期望: 1")

# 4. 仅物理(4)
print("\n4. 仅查看物理(4)...")
pending_physics = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=4",
                          headers={"Authorization": f"Bearer {teacher_token}"})
total_physics = pending_physics.get('total', 0)
print(f"  总数: {total_physics}")
print(f"✅ 期望: 1")

# 5. 同时查看数学和物理(2,4)
print("\n5. 查看数学和物理(2,4)...")
pending_math_physics = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=2,4",
                                  headers={"Authorization": f"Bearer {teacher_token}"})
total_math_physics = pending_math_physics.get('total', 0)
print(f"  总数: {total_math_physics}")
print(f"✅ 期望: 2")

# 6. 查看无权限科目(1)
print("\n6. 查看无权限科目(1)...")
pending_none = curl_json("GET", "http://localhost:5004/api/mistake/pending-reviews?page=1&pageSize=20&subjects=1",
                           headers={"Authorization": f"Bearer {teacher_token}"})
total_none = pending_none.get('total', 0)
print(f"  总数: {total_none}")
print(f"✅ 期望: 0")

print("\n=== 测试审核错题列表的科目筛选 ===\n")

# 审核数学
print("审核数学记录...")
review_detail_math = curl_json("GET", f"http://localhost:5004/api/mistake/review-detail/{upload_record_ids[0]}",
                               headers={"Authorization": f"Bearer {teacher_token}"})
math_mistake_id = None
if review_detail_math and review_detail_math.get('items'):
    math_mistake_id = review_detail_math['items'][0]['id']
    print(f"  审核 ID: {math_mistake_id}")
    
    curl_json("POST", "http://localhost:5004/api/mistake/review-item",
               headers={"Content-Type": "application/json", "Authorization": f"Bearer {teacher_token}"},
               data={"id": math_mistake_id, "reviewStatus": 2})
    
    curl_json("POST", "http://localhost:5004/api/mistake/complete-review",
               headers={"Content-Type": "application/json", "Authorization": f"Bearer {teacher_token}"},
               data={"sourceUploadId": upload_record_ids[0]})

time.sleep(2)

print("\n检查错题列表...")

print("\n查看全部错题...")
mistake_list_all = curl_json("GET", f"http://localhost:5004/api/mistake/list?studentId={student_id}&page=1&pageSize=20",
                               headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes = mistake_list_all.get('total', 0)
print("  结果:", json.dumps(mistake_list_all, indent=2, ensure_ascii=False))
print(f"  总数: {total_mistakes}")
print("✅ 期望: 1 (仅数学记录通过审核")

print("\n查看数学错题(2)...")
mistake_list_math = curl_json("GET", f"http://localhost:5004/api/mistake/list?studentId={student_id}&page=1&pageSize=20&subject=2",
                               headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes_math = mistake_list_math.get('total', 0)
print(f"  总数: {total_mistakes_math}")
print("✅ 期望: 1")

print("\n查看英语错题(3)...")
mistake_list_english = curl_json("GET", f"http://localhost:5004/api/mistake/list?studentId={student_id}&page=1&pageSize=20&subject=3",
                                   headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes_english = mistake_list_english.get('total', 0)
print(f"  总数: {total_mistakes_english}")
print("✅ 期望: 0")

print("\n查看数学和英语(2,3)...")
mistake_list_23 = curl_json("GET", f"http://localhost:5004/api/mistake/list?studentId={student_id}&page=1&pageSize=20&subject=2,3",
                              headers={"Authorization": f"Bearer {teacher_token}"})
total_mistakes_23 = mistake_list_23.get('total', 0)
print(f"  总数: {total_mistakes_23}")
print("✅ 期望: 1")

# 测试摘要
print("\n" + "="*60)
print("\n📊 测试摘要:")

passed = 0
total = 8

print(f"  全部科目待审核: {total_all} / 3 {'✅' if total_all == 3 else '❌'}")
print(f"  数学待审核: {total_math} / 1 {'✅' if total_math == 1 else '❌'}")
print(f"  英语待审核: {total_english} / 1 {'✅' if total_english == 1 else '❌'}")
print(f"  物理待审核: {total_physics} / 1 {'✅' if total_physics == 1 else '❌'}")
print(f"  数学+物理待审核: {total_math_physics} / 2 {'✅' if total_math_physics == 2 else '❌'}")
print(f"  语文待审核(无权限): {total_none} / 0 {'✅' if total_none == 0 else '❌'}")
print(f"  数学错题列表: {total_mistakes_math} / 1 {'✅' if total_mistakes_math == 1 else '❌'}")
print(f"  英语错题列表: {total_mistakes_english} / 0 {'✅' if total_mistakes_english == 0 else '❌'}")

if total_all == 3: passed += 1
if total_math == 1: passed += 1
if total_english == 1: passed += 1
if total_physics == 1: passed += 1
if total_math_physics == 2: passed += 1
if total_none == 0: passed += 1
if total_mistakes_math == 1: passed += 1
if total_mistakes_english == 0: passed += 1

print(f"\n✅ {passed}/{total} 个测试通过!")
print("\n测试完成!")
