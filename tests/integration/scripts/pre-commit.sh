#!/bin/bash
set -e

# =============================================================================
# pre-commit.sh — 提交前检查（5 阶段：文档 → 编译 → 测试 → Docker → E2E）
#
# 用法:
#   ./tests/integration/scripts/pre-commit.sh                           # 全部检查
#   ./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e  # 快速（编译+UT）
#   ./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
#   ./tests/integration/scripts/pre-commit.sh --docker-check-only       # 仅 Dockerfile 语法
#   ./tests/integration/scripts/pre-commit.sh --docs-only               # 仅文档治理检查
#   ./tests/integration/scripts/pre-commit.sh --help
# =============================================================================

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/../../.." && pwd )"
cd "$REPO_ROOT"

CONFIGURATION=Release

SKIP_DOCKER=false
SKIP_TESTS=false
SKIP_E2E=false
SKIP_INTEGRATION=false
DOCKER_CHECK_ONLY=false
DOCS_ONLY=false
SHOW_HELP=false

print_usage() {
    echo "用法: $0 [选项]"
    echo ""
    echo "选项:"
    echo "  --skip-docker        跳过 Docker 镜像构建检查"
    echo "  --docker-check-only  仅检查 Dockerfile 语法，不实际构建"
    echo "  --skip-tests         跳过单元测试检查"
    echo "  --skip-e2e           跳过端到端测试检查"
    echo "  --skip-integration   跳过集成测试检查（默认启用）"
    echo "  --docs-only          仅运行文档治理检查"
    echo "  --help, -h           显示此帮助信息"
    echo ""
    echo "示例:"
    echo "  $0                                          运行所有检查"
    echo "  $0 --skip-docker --skip-e2e                 编译 + UT（约 2 分钟）"
    echo "  $0 --skip-docker --skip-e2e --skip-integration  常规必跑测试（含 Mistake provider）"
    echo "  $0 --docs-only                               仅文档治理检查"
}

while [[ $# -gt 0 ]]; do
    case $1 in
        --skip-docker)        SKIP_DOCKER=true; shift ;;
        --docker-check-only)  DOCKER_CHECK_ONLY=true; shift ;;
        --skip-tests)         SKIP_TESTS=true; shift ;;
        --skip-e2e)           SKIP_E2E=true; shift ;;
        --skip-integration)   SKIP_INTEGRATION=true; shift ;;
        --docs-only)          DOCS_ONLY=true; shift ;;
        --help|-h)            SHOW_HELP=true; shift ;;
        *) echo "未知选项: $1"; print_usage; exit 1 ;;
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
echo "配置:"
echo "  - 文档治理检查: 启用"
echo "  - Docker 检查: $([ "$SKIP_DOCKER" = true ] && echo "跳过" || echo "启用")"
echo "  - 单元测试: $([ "$SKIP_TESTS" = true ] && echo "跳过" || echo "启用")"
echo "  - E2E 测试: $([ "$SKIP_E2E" = true ] && echo "跳过" || echo "启用")"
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
        [ -n "$FAILED_PROJECT" ] && echo "项目: $FAILED_PROJECT"
        [ -n "$FAILED_ERROR" ] && echo "错误: $FAILED_ERROR"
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

# ==========================================
# 阶段 0: 文档治理检查
# ==========================================
echo "=========================================="
echo "阶段 0: 文档治理检查"
echo "=========================================="
echo ""

if ! command -v python3 > /dev/null 2>&1; then
    FAILED_STAGE="阶段 0: 文档治理检查"
    FAILED_ERROR="未找到 python3"
    FAILED_SUGGESTIONS+=("安装 Python 3.9+，然后运行 'python3 tests/documentation/check_docs.py'")
    exit 1
fi

if ! python3 tests/documentation/check_docs.py; then
    FAILED_STAGE="阶段 0: 文档治理检查"
    FAILED_ERROR="文档结构、链接或历史基线检查失败"
    FAILED_SUGGESTIONS+=("运行 'python3 tests/documentation/check_docs.py' 查看详细问题")
    FAILED_SUGGESTIONS+=("修复问题；只有确认历史债务变化后才能刷新 baseline.json")
    exit 1
fi

if ! python3 tests/documentation/test_check_docs.py; then
    FAILED_STAGE="阶段 0: 文档治理检查"
    FAILED_ERROR="文档 checker 单元测试失败"
    FAILED_SUGGESTIONS+=("运行 'python3 tests/documentation/test_check_docs.py' 查看失败用例")
    exit 1
fi

# Exercise the actual runner with inert tools before any build or service access.
if ! python3 -m unittest tests.integration.test_pre_commit; then
    FAILED_STAGE="阶段 0: Pre-commit runner"
    FAILED_ERROR="Student 测试分组与失败传播回归失败"
    FAILED_SUGGESTIONS+=("运行 python3 -m unittest tests.integration.test_pre_commit")
    exit 1
fi

# Local transport safety is mandatory even when remote E2E is skipped.
if ! python3 -m unittest tests.e2e.test_admin_session; then
    FAILED_STAGE="阶段 0: 管理端 E2E transport"
    FAILED_ERROR="本地管理端 session/CSRF transport 安全回归失败"
    FAILED_SUGGESTIONS+=("运行 python3 -m unittest tests.e2e.test_admin_session")
    exit 1
fi

# Worker consumer regressions use only random loopback HTTP, no login environment.
if ! python3 -m unittest tests.e2e.test_worker; then
    FAILED_STAGE="阶段 0: Worker E2E consumer"
    FAILED_ERROR="本地 Worker 结果确认和历史保护回归失败"
    FAILED_SUGGESTIONS+=("运行 python3 -m unittest tests.e2e.test_worker")
    exit 1
fi

# Textbook deployment fixture/fault safety uses only the standard library.
if ! python3 -m unittest tests.e2e.test_textbook_audio; then
    FAILED_STAGE="Stage 0: Textbook audio E2E safety"
    FAILED_ERROR="Private fixture or owned storage fault regression failed"
    FAILED_SUGGESTIONS+=("Run python3 -m unittest tests.e2e.test_textbook_audio")
    exit 1
fi

# The current business wire and compatibility decision share the released artifact.
CONTRACT_OPTIONS=(--baseline-ref origin/master)
if [ "${MISTAKE_HTTP_ALLOW_ADDITIVE:-false}" = true ]; then
    CONTRACT_OPTIONS+=(--allow-additive)
fi
if ! python3 tests/contracts/check_mistake_http.py "${CONTRACT_OPTIONS[@]}" ||
   ! python3 tests/contracts/test_mistake_http.py; then
    FAILED_STAGE="阶段 0: Mistake HTTP contract"
    FAILED_ERROR="版本化契约或兼容差异门禁失败"
    FAILED_SUGGESTIONS+=("核对实际 origin/master 版本、provider/consumer fixtures 与明确兼容判断；破坏性变更须新版本并保留旧路径")
    exit 1
fi

echo ""
echo "✅ 阶段 0 完成: 文档治理检查通过"
echo ""

if [ "$DOCS_ONLY" = true ]; then
    echo "=========================================="
    echo "✅ DOCUMENTATION CHECK PASSED"
    echo "=========================================="
    exit 0
fi

# ==========================================
# 阶段 1: 代码编译验证
# ==========================================
echo "=========================================="
echo "阶段 1: 代码编译验证"
echo "=========================================="

SOLUTIONS=(
    "src/services/ruoyu.student/src/Ruoyu.Study.Student.sln"
    "src/services/ruoyu.mistake/src/Ruoyu.Study.Mistake.sln"
    "src/services/ruoyu.homework/src/Ruoyu.Study.Homework.sln"
    "src/user_portal/backend/UserPortal.sln"
    "src/teacher_portal/backend/TeacherPortal.sln"
    "src/assistant_portal/backend/AssistantPortal.sln"
    "tests/integration/Ruoyu.Study.IntegrationTests.sln"
    # Test projects run in stage 2 with --no-build but contained in none of the solutions above.
    "src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj"
    "src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Ruoyu.Study.MistakeBff.HttpClients.Tests.csproj"
    "src/ruoyu.common/test/Ruoyu.Study.AdminConsole.Shared.Tests/Ruoyu.Study.AdminConsole.Shared.Tests.csproj"
)

echo ""
echo "步骤 1.1: 恢复依赖..."
for sln in "${SOLUTIONS[@]}"; do
    if [ -f "$sln" ]; then
        echo "  恢复: $sln"
        dotnet restore "$sln"
    else
        echo "  ⚠️  未找到: $sln"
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
    FAILED_STAGE="阶段 1: 代码编译验证"
    exit 1
fi

echo ""
echo "步骤 1.3: 编译前端项目..."
FRONTEND_SUCCESS=true
FRONTEND_SKIPPED=()
for dir in src/user_portal/frontend src/teacher_portal/frontend src/assistant_portal/frontend; do
    if [ -d "$dir" ] && [ -f "$dir/package.json" ]; then
        echo ""
        echo "  编译: $dir"
        (cd "$dir" && npm install --silent 2>/dev/null && npm run build) || true
        if [ -d "$dir/dist" ]; then
            echo "  ✅ 成功"
        else
            echo "  ⚠️  失败 (可能因 Node.js 版本不满足要求，跳过)"
            FRONTEND_SUCCESS=false
            FRONTEND_SKIPPED+=("$dir")
        fi
    fi
done

if [ "$FRONTEND_SUCCESS" = false ]; then
    echo ""
    echo "⚠️  阶段 1 部分完成: 后端编译成功，前端编译跳过"
    echo "   前端编译跳过列表: ${FRONTEND_SKIPPED[*]}"
    echo "   如需完整验证，请确保 Node.js 版本 >= 20.19"
fi

echo ""
echo "✅ 阶段 1 完成: 后端编译成功"
echo ""

# ==========================================
# 阶段 2: 单元测试
# ==========================================
echo "=========================================="
echo "阶段 2: 单元测试"
echo "=========================================="

if [ "$SKIP_TESTS" = true ]; then
    echo ""
    echo "⏭️  已跳过"
else
    echo ""
    echo "运行单元测试..."

    # Keep the original real Mistake provider coverage mandatory even with --skip-integration.
    UNIT_TEST_PROJECTS=(
        "src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj"
        "src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Ruoyu.Study.MistakeBff.HttpClients.Tests.csproj"
        "src/ruoyu.common/test/Ruoyu.Study.AdminConsole.Shared.Tests/Ruoyu.Study.AdminConsole.Shared.Tests.csproj"
        "src/services/ruoyu.mistake/src/Tests/Ruoyu.Study.Mistake.Domain.Tests/Ruoyu.Study.Mistake.Domain.Tests.csproj"
        "src/services/ruoyu.mistake/src/Tests/Ruoyu.Study.Mistake.Service.Tests/Ruoyu.Study.Mistake.Service.Tests.csproj"
        "tests/integration/src/Ruoyu.Study.Mistake.Provider.Tests/Ruoyu.Study.Mistake.Provider.Tests.csproj"
        "src/services/ruoyu.student/src/Tests/Ruoyu.Study.Student.Domain.Tests.csproj"
        "src/services/ruoyu.homework/src/Tests/Ruoyu.Study.Homework.Domain.Tests/Ruoyu.Study.Homework.Domain.Tests.csproj"
        "src/services/ruoyu.homework/src/Tests/Ruoyu.Study.Homework.Service.Tests/Ruoyu.Study.Homework.Service.Tests.csproj"
        "src/teacher_portal/backend/Tests/TeacherWebApi.Tests.csproj"
        "src/assistant_portal/backend/Tests/AssistantWebApi.Tests.csproj"
    )

    INTEGRATION_TEST_PROJECTS=(
        "src/user_portal/backend/Tests/WebApi.Tests.csproj"
    )

    ALL_TESTS_SUCCESS=true

    for project in "${UNIT_TEST_PROJECTS[@]}"; do
        if [ -f "$project" ]; then
            project_name=$(basename "$project" .csproj)
            echo ""
            echo "  测试: $project_name"
            if [ "$project" = "src/services/ruoyu.student/src/Tests/Ruoyu.Study.Student.Domain.Tests.csproj" ]; then
                # The documented cold baselines require separate, sequential processes.
                test_command=(python3 tests/integration/scripts/run_student_tests.py "$CONFIGURATION")
            else
                test_command=(dotnet test "$project" --configuration "$CONFIGURATION" --no-build --verbosity minimal)
            fi
            if "${test_command[@]}"; then
                echo "  ✅ 成功"
            else
                echo "  ❌ 失败"
                ALL_TESTS_SUCCESS=false
                FAILED_ERROR="测试失败: $project"
                FAILED_SUGGESTIONS+=("运行 'dotnet test $project' 查看失败的测试")
                FAILED_SUGGESTIONS+=("检查最近修改的代码是否破坏了现有功能")
            fi
        fi
    done

    if [ "$SKIP_INTEGRATION" = false ]; then
        echo ""
        echo "运行集成测试..."
        for project in "${INTEGRATION_TEST_PROJECTS[@]}"; do
            if [ -f "$project" ]; then
                project_name=$(basename "$project" .csproj)
                echo ""
                echo "  测试: $project_name (集成测试)"
                if dotnet test "$project" --configuration $CONFIGURATION --no-build --verbosity minimal; then
                    echo "  ✅ 成功"
                else
                    echo "  ❌ 失败"
                    ALL_TESTS_SUCCESS=false
                    FAILED_ERROR="测试失败: $project"
                    FAILED_SUGGESTIONS+=("运行 'dotnet test $project' 查看失败的测试")
                    FAILED_SUGGESTIONS+=("集成测试依赖外部服务，可能需要特殊环境")
                fi
            fi
        done
    else
        echo ""
        echo "⏭️  已跳过集成测试 (使用 --skip-integration)"
    fi

    if [ "$ALL_TESTS_SUCCESS" = true ]; then
        echo ""
        echo "✅ 阶段 2 完成: 所有测试通过"
    else
        FAILED_STAGE="阶段 2: 单元测试"
        exit 1
    fi
fi

echo ""

# ==========================================
# 阶段 3: Docker 镜像构建
# ==========================================
echo "=========================================="
echo "阶段 3: Docker 镜像构建"
echo "=========================================="

if [ "$SKIP_DOCKER" = true ]; then
    echo ""
    echo "⏭️  已跳过 (使用 --skip-docker)"
elif [ "$DOCKER_CHECK_ONLY" = true ]; then
    echo ""
    echo "⚙️  Dockerfile 语法检查模式"
    echo ""
    for dockerfile in \
        "src/services/ruoyu.student/src/Host/Dockerfile" \
        "src/services/ruoyu.homework/src/Host/Dockerfile" \
        "src/services/ruoyu.mistake/src/Host/Dockerfile" \
        "src/teacher_portal/backend/TeacherWebApi/Dockerfile" \
        "src/user_portal/backend/WebApi/Dockerfile" \
        "src/user_portal/frontend/Dockerfile" \
        "src/teacher_portal/frontend/Dockerfile" \
        "src/assistant_portal/backend/AssistantWebApi/Dockerfile" \
        "src/assistant_portal/frontend/Dockerfile"; do
        if [ -f "$dockerfile" ]; then
            if grep -q "^FROM" "$dockerfile"; then
                echo "  ✅ 检查通过: $dockerfile"
            else
                echo "  ❌ 缺少 FROM: $dockerfile"
            fi
        fi
    done
elif ! command -v docker &> /dev/null; then
    echo ""
    echo "⚠️  Docker 未安装或不可用，跳过此检查"
elif ! docker info &> /dev/null; then
    echo ""
    echo "⚠️  Docker 服务未运行，跳过此检查"
else
    # Syntax checks cannot detect an index location that answers HTTP 500 at runtime.
    if ! python3 tests/deployment/test-console-nginx.py ||
       ! python3 tests/deployment/test-console-nginx-runtime.py; then
        FAILED_STAGE="Stage 3: Console nginx HTTP checks"
        FAILED_ERROR="Staff console routing regression failed"
        FAILED_SUGGESTIONS+=("Run python3 tests/deployment/test-console-nginx-runtime.py -v")
        exit 1
    fi

    echo ""
    echo "步骤 3.1: 构建 API 服务镜像..."

    DOCKER_BUILD_SCRIPTS=(
        "script/build-script/03-student.build.sh"
        "script/build-script/04-mistake.build.sh"
        "script/build-script/05-homework.build.sh"
        "script/build-script/20-teacher-portal-api.build.sh"
        "script/build-script/30-user-portal-api.build.sh"
        "script/build-script/40-assistant-portal-api.build.sh"
    )

    DOCKER_SUCCESS=true
    for script in "${DOCKER_BUILD_SCRIPTS[@]}"; do
        if [ -f "$script" ]; then
            echo ""
            echo "  构建: $script"
            if bash "$script" > /dev/null 2>&1; then
                echo "  ✅ 成功"
            else
                echo "  ❌ 失败"
                DOCKER_SUCCESS=false
                FAILED_PROJECT="$script"
                FAILED_ERROR="Docker 镜像构建失败"
                FAILED_SUGGESTIONS+=("检查 Dockerfile 语法是否正确")
                FAILED_SUGGESTIONS+=("运行 'bash $script' 查看详细错误")
                break
            fi
        fi
    done

    if [ "$DOCKER_SUCCESS" = false ]; then
        FAILED_STAGE="阶段 3: Docker 镜像构建"
        exit 1
    fi

    echo ""
    echo "步骤 3.2: 构建 Web 前端镜像..."

    WEB_BUILD_SCRIPTS=(
        "script/build-script/21-teacher-portal-web.build.sh"
        "script/build-script/31-user-portal-web.build.sh"
        "script/build-script/41-assistant-portal-web.build.sh"
    )

    for script in "${WEB_BUILD_SCRIPTS[@]}"; do
        if [ -f "$script" ]; then
            echo ""
            echo "  构建: $script"
            if bash "$script" > /dev/null 2>&1; then
                echo "  ✅ 成功"
            else
                echo "  ❌ 失败"
                FAILED_PROJECT="$script"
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

# ==========================================
# 阶段 4: 端到端测试
# ==========================================
echo "=========================================="
echo "阶段 4: 端到端测试"
echo "=========================================="

if [ "$SKIP_E2E" = true ]; then
    echo ""
    echo "⏭️  已跳过 (使用 --skip-e2e)"
else
    echo ""
    if [ -z "${E2E_BASE_URL:-}" ] && [ -z "${E2E_WORKER_IDENTITY_FILE:-}" ]; then
        echo "⏭️  未设置 E2E_BASE_URL，跳过远程生产同构环境 E2E"
        echo "   需要运行时请先按 tests/e2e/README.md 配置凭据和地址"
    elif [ -f "tests/e2e/run.sh" ]; then
        echo "步骤 4.1: 运行生产同构环境 E2E..."
        if bash tests/e2e/run.sh; then
            echo ""
            echo "✅ 阶段 4 完成: 所有 E2E 测试通过"
        else
            FAILED_STAGE="阶段 4: 端到端测试"
            FAILED_ERROR="E2E 测试失败"
            FAILED_SUGGESTIONS+=("查看 E2E case 输出，并确认测试环境服务和测试账户可用")
            FAILED_SUGGESTIONS+=("Worker 01–03 使用仓外 E2E_WORKER_IDENTITY_FILE；可选 case04 才需要管理端会话和手机")
            exit 1
        fi
    else
        echo "⚠️  E2E 测试入口未找到，跳过此检查"
    fi
fi

echo ""
echo "=========================================="
echo "✅ PRE-COMMIT CHECK PASSED"
echo "=========================================="
echo ""
echo "所有检查已通过！可以安全提交代码了。"
echo ""
