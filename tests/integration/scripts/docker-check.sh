#!/bin/bash
# Dockerfile 综合检查工具
# 功能：
# 1. 检查 Dockerfile 基本语法
# 2. 检查路径引用是否正确
# 3. 检查依赖锁定文件
# 4. 检查最佳实践

set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../../.." && pwd)"
cd "$REPO_ROOT"

echo "=========================================="
echo "Dockerfile 综合检查工具"
echo "=========================================="
echo ""

ERROR_COUNT=0
WARNING_COUNT=0

# 定义所有 Dockerfile
DOCKERFILES=(
    "scripts/2.identity/1.build/Dockerfile"
    "scripts/3.student/1.build/Dockerfile"
    "scripts/4.homework/1.build/Dockerfile"
    "scripts/5.mistake/1.build/Dockerfile"
    "scripts/6.questionbank/1.build/Dockerfile"
    "scripts/7.vocabulary/1.build/Dockerfile"
    "scripts/8.teacher-portal/1.build.api/Dockerfile"
    "scripts/8.teacher-portal/2.build.web/Dockerfile"
    "scripts/9.admin-portal/1.build/Dockerfile"
    "scripts/10.user-portal/1.build.api/Dockerfile"
    "scripts/10.user-portal/2.build.web/Dockerfile"
)

# 检查 .dockerignore
echo "检查根目录 .dockerignore..."
if [ ! -f ".dockerignore" ]; then
    echo "  ⚠️  根目录缺少 .dockerignore 文件"
    WARNING_COUNT=$((WARNING_COUNT + 1))
else
    echo "  ✅ 找到 .dockerignore"
fi

echo ""
echo "检查 Dockerfile..."
echo "----------------------------------------"

for dockerfile in "${DOCKERFILES[@]}"; do
    if [ ! -f "$dockerfile" ]; then
        echo "  ❌ 文件不存在: $dockerfile"
        ERROR_COUNT=$((ERROR_COUNT + 1))
        continue
    fi
    
    echo ""
    echo "检查: $dockerfile"
    
    # === 基本语法检查 ===
    local_errors=0
    local_warnings=0
    
    if ! grep -q "^FROM" "$dockerfile"; then
        echo "    ❌ 缺少 FROM 指令"
        local_errors=$((local_errors + 1))
    fi
    
    if ! grep -q "WORKDIR" "$dockerfile"; then
        echo "    ⚠️  缺少 WORKDIR 指令"
        local_warnings=$((local_warnings + 1))
    fi
    
    if grep -q "npm install -g" "$dockerfile"; then
        echo "    ⚠️  避免使用 npm install -g"
        local_warnings=$((local_warnings + 1))
    fi
    
    # === 检查路径引用 ===
    dockerfile_dir=$(dirname "$dockerfile")
    while IFS= read -r line; do
        if [[ "$line" =~ ^COPY[[:space:]]+([^[:space:]]+)[[:space:]] ]]; then
            src="${BASH_REMATCH[1]}"
            # 跳过特殊路径
            if [[ "$src" == "--from="* || "$src" == "." || "$src" == "./" || "$src" == "*" || "$src" == *"package.json"* || "$src" == *"package-lock.json"* ]]; then
                continue
            fi
            
            # 检查相对于项目根目录的路径
            found=false
            if [ -e "$src" ]; then
                found=true
            elif [ -e "$(dirname "$dockerfile_dir")/../../$src" ]; then
                found=true
            elif [ -e "$(dirname "$dockerfile_dir")/../$src" ]; then
                found=true
            fi
            
            if [ "$found" = false ]; then
                echo "    ⚠️  可能的路径问题: $src (未找到)"
                local_warnings=$((local_warnings + 1))
            fi
        fi
    done < "$dockerfile"
    
    # === 检查依赖锁定 ===
    if grep -q "npm ci\|npm install" "$dockerfile"; then
        if ! grep -q "package-lock.json\|npm-shrinkwrap.json" "$dockerfile"; then
            echo "    💡 提示: 建议使用 npm ci 和 package-lock.json"
        fi
    fi
    
    if [ $local_errors -gt 0 ]; then
        echo "    ❌ 检查失败 ($local_errors 个错误)"
        ERROR_COUNT=$((ERROR_COUNT + local_errors))
    elif [ $local_warnings -gt 0 ]; then
        echo "    ⚠️  检查通过，但有 $local_warnings 个警告"
        WARNING_COUNT=$((WARNING_COUNT + local_warnings))
    else
        echo "    ✅ 检查通过"
    fi
done

# === 检查已知的路径引用问题 ===
echo ""
echo "检查已知路径引用问题..."
if grep -q "scripts/7.teacher-portal" "scripts/8.teacher-portal/2.build.web/Dockerfile" 2>/dev/null; then
    echo "  ❌ 发现路径引用错误"
    ERROR_COUNT=$((ERROR_COUNT + 1))
fi

# === 汇总结果 ===
echo ""
echo "=========================================="
echo "检查结果汇总"
echo "=========================================="
echo "错误: $ERROR_COUNT"
echo "警告: $WARNING_COUNT"
echo ""

if [ $ERROR_COUNT -gt 0 ]; then
    echo "❌ 检查失败，请修复错误后再继续"
    exit 1
elif [ $WARNING_COUNT -gt 0 ]; then
    echo "⚠️ 检查完成，但有警告建议处理"
    echo "如需跳过，请使用 --skip-docker 选项"
else
    echo "✅ 检查通过！"
fi
