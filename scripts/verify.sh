#!/bin/bash
set -e

echo "=========================================="
echo "本地代码验证 (无需 Docker)"
echo "=========================================="

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$REPO_ROOT"

CONFIGURATION=Release

# 所有需要验证的解决方案
SOLUTIONS=(
    "backend/QuantumZhou.Identity/QuantumZhou.Identity.sln"
    "backend/ruoyu.student/Ruoyu.Study.Student.sln"
    "backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln"
    "backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln"
    "backend/ruoyu.homework/Ruoyu.Study.Homework.sln"
    "backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln"
    "admin_portal/AdminPortal.sln"
    "user_portal/UserPortal.sln"
    "teacher_portal/TeacherPortal.sln"
)

# 先统一 restore
echo ""
echo "步骤1: 恢复依赖..."
for sln in "${SOLUTIONS[@]}"; do
    if [ -f "$sln" ]; then
        echo "  恢复: $sln"
        dotnet restore "$sln"
    fi
done

# 验证编译
echo ""
echo "步骤2: 验证编译..."
ALL_SUCCESS=true
FAILED=()

for sln in "${SOLUTIONS[@]}"; do
    if [ -f "$sln" ]; then
        echo ""
        echo "=========================================="
        echo "验证: $sln"
        echo "=========================================="
        
        if dotnet build "$sln" --configuration $CONFIGURATION --no-restore; then
            echo "✅ $sln: 编译成功"
        else
            echo "❌ $sln: 编译失败"
            ALL_SUCCESS=false
            FAILED+=("$sln")
        fi
    fi
done

# 结果总结
echo ""
echo "=========================================="
echo "验证结果总结"
echo "=========================================="

if [ "$ALL_SUCCESS" = true ]; then
    echo "✅ 所有项目编译成功！"
    echo ""
    echo "现在可以安全使用 scripts/ 里的 Docker build 脚本了。"
    exit 0
else
    echo "❌ 以下项目编译失败："
    for sln in "${FAILED[@]}"; do
        echo "  - $sln"
    done
    echo ""
    echo "请先修复编译错误，再使用 Docker build。"
    exit 1
fi
