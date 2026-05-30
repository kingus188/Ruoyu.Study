#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$REPO_ROOT"

CONFIGURATION=Release

SKIP_DOCKER=false
SKIP_TESTS=false
INCLUDE_E2E=false
SHOW_HELP=false

print_usage() {
    echo "用法: $0 [选项]"
    echo ""
    echo "选项:"
    echo "  --skip-docker      跳过 Docker 镜像构建检查"
    echo "  --skip-tests       跳过单元测试检查"
    echo "  --include-e2e      包含端到端测试检查"
    echo "  --help, -h         显示此帮助信息"
    echo ""
    echo "示例:"
    echo "  $0                 运行所有检查"
    echo "  $0 --skip-docker   跳过 Docker 构建"
    echo "  $0 --include-e2e   包含 E2E 测试"
}

while [[ $# -gt 0 ]]; do
    case $1 in
        --skip-docker)
            SKIP_DOCKER=true
            shift
            ;;
        --skip-tests)
            SKIP_TESTS=true
            shift
            ;;
        --include-e2e)
            INCLUDE_E2E=true
            shift
            ;;
        --help|-h)
            SHOW_HELP=true
            shift
            ;;
        *)
            echo "未知选项: $1"
            print_usage
            exit 1
            ;;
    esac
done

if [ "$SHOW_HELP" = true ]; then
    print_usage
    exit 0
fi

echo "=========================================="
echo "提交前检查 (Pre-Commit Check)"
echo "=========================================="
echo ""

FAILED_STAGE=""
FAILED_PROJECT=""
FAILED_ERROR=""
FAILED_SUGGESTIONS=()

cleanup() {
    if [ -n "$FAILED_STAGE" ]; then
        echo ""
        echo "=========================================="
        echo "❌ PRE-COMMIT CHECK FAILED"
        echo "=========================================="
        echo ""
        echo "阶段: $FAILED_STAGE"
        if [ -n "$FAILED_PROJECT" ]; then
            echo "项目: $FAILED_PROJECT"
        fi
        if [ -n "$FAILED_ERROR" ]; then
            echo "错误: $FAILED_ERROR"
        fi
        echo ""
        echo "修复建议:"
        for suggestion in "${FAILED_SUGGESTIONS[@]}"; do
            echo "  $suggestion"
        done
        echo ""
        echo "=========================================="
        exit 1
    fi
}

trap cleanup EXIT

echo "配置:"
echo "  - Docker 检查: $([ "$SKIP_DOCKER" = true ] && echo "跳过" || echo "启用")"
echo "  - 单元测试: $([ "$SKIP_TESTS" = true ] && echo "跳过" || echo "启用")"
echo "  - E2E 测试: $([ "$INCLUDE_E2E" = true ] && echo "启用" || echo "跳过")"
echo ""

echo "=========================================="
echo "阶段 1: 代码编译验证"
echo "=========================================="

FAILED_STAGE="阶段 1: 代码编译验证"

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

echo ""
echo "步骤 1.1: 恢复依赖..."
for sln in "${SOLUTIONS[@]}"; do
    if [ -f "$sln" ]; then
        echo "  恢复: $sln"
        dotnet restore "$sln"
    fi
done

echo ""
echo "步骤 1.2: 编译后端项目..."
ALL_BUILD_SUCCESS=true
for sln in "${SOLUTIONS[@]}"; do
    if [ -f "$sln" ]; then
        echo ""
        echo "  编译: $sln"
        if dotnet build "$sln" --configuration $CONFIGURATION --no-restore; then
            echo "  ✅ 成功"
        else
            echo "  ❌ 失败"
            ALL_BUILD_SUCCESS=false
            FAILED_PROJECT="$sln"
            FAILED_ERROR="编译失败"
            FAILED_SUGGESTIONS+=("检查代码语法错误")
            FAILED_SUGGESTIONS+=("运行 'dotnet build $sln' 查看详细错误")
            break
        fi
    fi
done

if [ "$ALL_BUILD_SUCCESS" = false ]; then
    exit 1
fi

echo ""
echo "步骤 1.3: 编译前端项目..."
FRONTEND_SUCCESS=true
for dir in admin_portal/frontend user_portal/frontend teacher_portal/frontend; do
    if [ -d "$dir" ] && [ -f "$dir/package.json" ]; then
        echo ""
        echo "  编译: $dir"
        (cd "$dir" && npm install --silent 2>/dev/null && npm run build)
        if [ $? -eq 0 ]; then
            echo "  ✅ 成功"
        else
            echo "  ❌ 失败"
            FRONTEND_SUCCESS=false
            FAILED_PROJECT="$dir"
            FAILED_ERROR="前端编译失败"
            FAILED_SUGGESTIONS+=("检查 npm 依赖是否正确")
            FAILED_SUGGESTIONS+=("运行 'cd $dir && npm run build' 查看详细错误")
            break
        fi
    fi
done

if [ "$FRONTEND_SUCCESS" = false ]; then
    exit 1
fi

echo ""
echo "✅ 阶段 1 完成: 所有项目编译成功"
echo ""

echo "=========================================="
echo "阶段 2: 单元测试"
echo "=========================================="

if [ "$SKIP_TESTS" = true ]; then
    echo ""
    echo "⏭️  已跳过"
else
    FAILED_STAGE="阶段 2: 单元测试"
    echo ""
    echo "运行单元测试..."
    
    if dotnet test --configuration $CONFIGURATION --verbosity normal; then
        echo ""
        echo "✅ 阶段 2 完成: 所有测试通过"
    else
        FAILED_ERROR="测试失败"
        FAILED_SUGGESTIONS+=("运行 'dotnet test' 查看失败的测试")
        FAILED_SUGGESTIONS+=("检查最近修改的代码是否破坏了现有功能")
        FAILED_SUGGESTIONS+=("运行 './coverage.sh' 查看代码覆盖率")
        exit 1
    fi
fi

echo ""

echo "=========================================="
echo "阶段 3: Docker 镜像构建"
echo "=========================================="

if [ "$SKIP_DOCKER" = true ]; then
    echo ""
    echo "⏭️  已跳过 (使用 --skip-docker)"
elif ! command -v docker &> /dev/null; then
    echo ""
    echo "⚠️  Docker 未安装或不可用，跳过此检查"
    echo "   如需验证 Docker 构建，请先安装 Docker"
    echo "   或使用 --skip-docker 跳过此检查"
else
    FAILED_STAGE="阶段 3: Docker 镜像构建"
    echo ""
    echo "步骤 3.1: 构建 API 服务镜像..."
    
    DOCKER_BUILD_DIRS=(
        "scripts/2.identity/1.build"
        "scripts/3.student/1.build"
        "scripts/4.homework/1.build"
        "scripts/5.mistake/1.build"
        "scripts/6.questionbank/1.build"
        "scripts/7.vocabulary/1.build"
        "scripts/8.teacher-portal/1.build.api"
        "scripts/9.admin-portal/1.build"
        "scripts/10.user-portal/1.build.api"
    )
    
    DOCKER_SUCCESS=true
    for dir in "${DOCKER_BUILD_DIRS[@]}"; do
        if [ -f "$dir/build.sh" ]; then
            echo ""
            echo "  构建: $dir"
            if "$dir/build.sh" > /dev/null 2>&1; then
                echo "  ✅ 成功"
            else
                echo "  ❌ 失败"
                DOCKER_SUCCESS=false
                FAILED_PROJECT="$dir"
                FAILED_ERROR="Docker 镜像构建失败"
                FAILED_SUGGESTIONS+=("检查 Dockerfile 语法是否正确")
                FAILED_SUGGESTIONS+=("运行 '$dir/build.sh' 查看详细错误")
                FAILED_SUGGESTIONS+=("确保代码在本地能够成功编译")
                break
            fi
        fi
    done
    
    if [ "$DOCKER_SUCCESS" = false ]; then
        exit 1
    fi
    
    echo ""
    echo "步骤 3.2: 构建 Web 前端镜像..."
    
    WEB_BUILD_DIRS=(
        "scripts/8.teacher-portal/2.build.web"
        "scripts/10.user-portal/2.build.web"
    )
    
    for dir in "${WEB_BUILD_DIRS[@]}"; do
        if [ -f "$dir/build.sh" ]; then
            echo ""
            echo "  构建: $dir"
            if "$dir/build.sh" > /dev/null 2>&1; then
                echo "  ✅ 成功"
            else
                echo "  ❌ 失败"
                FAILED_PROJECT="$dir"
                FAILED_ERROR="Web 镜像构建失败"
                FAILED_SUGGESTIONS+=("检查 Dockerfile 语法是否正确")
                FAILED_SUGGESTIONS+=("确保前端能够成功编译")
                exit 1
            fi
        fi
    done
    
    echo ""
    echo "✅ 阶段 3 完成: 所有 Docker 镜像构建成功"
fi

echo ""

echo "=========================================="
echo "阶段 4: 端到端测试"
echo "=========================================="

if [ "$INCLUDE_E2E" = false ]; then
    echo ""
    echo "⏭️  已跳过 (默认跳过 E2E 测试)"
    echo "   如需运行 E2E 测试，请使用 --include-e2e 参数"
    echo ""
    echo "=========================================="
    echo "✅ PRE-COMMIT CHECK PASSED"
    echo "=========================================="
    echo ""
    echo "所有检查已通过！可以安全提交代码了。"
    echo ""
    exit 0
fi

FAILED_STAGE="阶段 4: 端到端测试"
echo ""
echo "⚠️  E2E 测试需要所有后端服务运行"
echo "   这可能需要较长时间..."
echo ""

echo "步骤 4.1: 启动测试服务..."
if [ -f ".testcode/start-all.sh" ]; then
    echo "  启动服务 (后台运行)..."
    nohup .testcode/start-all.sh > .testcode/logs/e2e-startup.log 2>&1 &
    echo "  等待服务启动 (30秒)..."
    sleep 30
    
    echo "步骤 4.2: 运行 E2E 测试..."
    
    E2E_SUCCESS=true
    
    if [ -f ".testcode/run_test1.sh" ]; then
        echo ""
        echo "  运行: 手动指派错题测试"
        if .testcode/run_test1.sh; then
            echo "  ✅ 成功"
        else
            echo "  ❌ 失败"
            E2E_SUCCESS=false
        fi
    fi
    
    if [ -f ".testcode/run_test2.py" ]; then
        echo ""
        echo "  运行: 教师驳回调错题测试"
        if python3 .testcode/run_test2.py; then
            echo "  ✅ 成功"
        else
            echo "  ❌ 失败"
            E2E_SUCCESS=false
        fi
    fi
    
    echo ""
    echo "步骤 4.3: 清理测试服务..."
    if [ -f ".testcode/pid_"* ]; then
        kill $(cat .testcode/pid_*) 2>/dev/null || true
    fi
    
    if [ "$E2E_SUCCESS" = false ]; then
        FAILED_ERROR="E2E 测试失败"
        FAILED_SUGGESTIONS+=("检查服务是否正常启动")
        FAILED_SUGGESTIONS+=("查看 .testcode/logs/ 目录下的日志")
        FAILED_SUGGESTIONS+=("确保所有依赖服务 (PostgreSQL, Redis, S3) 可用")
        exit 1
    fi
    
    echo ""
    echo "✅ 阶段 4 完成: 所有 E2E 测试通过"
else
    echo ""
    echo "⚠️  E2E 测试脚本未找到，跳过此检查"
fi

echo ""
echo "=========================================="
echo "✅ PRE-COMMIT CHECK PASSED"
echo "=========================================="
echo ""
echo "所有检查已通过！可以安全提交代码了。"
echo ""
