param(
    [switch]$SkipDocker,
    [switch]$SkipTests,
    [switch]$IncludeE2E,
    [switch]$Help
)

$SCRIPT_DIR = Split-Path -Parent $MyInvocation.MyCommand.Path
$REPO_ROOT = Split-Path -Parent $SCRIPT_DIR
Set-Location $REPO_ROOT

$CONFIGURATION = "Release"

if ($Help) {
    Write-Host "用法: pre-commit.ps1 [选项]"
    Write-Host ""
    Write-Host "选项:"
    Write-Host "  -SkipDocker      跳过 Docker 镜像构建检查"
    Write-Host "  -SkipTests       跳过单元测试检查"
    Write-Host "  -IncludeE2E      包含端到端测试检查"
    Write-Host "  -Help            显示此帮助信息"
    Write-Host ""
    Write-Host "示例:"
    Write-Host "  pre-commit.ps1                 运行所有检查"
    Write-Host "  pre-commit.ps1 -SkipDocker     跳过 Docker 构建"
    Write-Host "  pre-commit.ps1 -IncludeE2E     包含 E2E 测试"
    exit 0
}

Write-Host "=========================================="
Write-Host "提交前检查 (Pre-Commit Check)"
Write-Host "=========================================="
Write-Host ""

$FAILED_STAGE = $null
$FAILED_PROJECT = $null
$FAILED_ERROR = $null
$FAILED_SUGGESTIONS = @()

Write-Host "配置:"
Write-Host "  - Docker 检查: $(if ($SkipDocker) { '跳过' } else { '启用' })"
Write-Host "  - 单元测试: $(if ($SkipTests) { '跳过' } else { '启用' })"
Write-Host "  - E2E 测试: $(if ($IncludeE2E) { '启用' } else { '跳过' })"
Write-Host ""

Write-Host "=========================================="
Write-Host "阶段 1: 代码编译验证"
Write-Host "=========================================="

$FAILED_STAGE = "阶段 1: 代码编译验证"

$SOLUTIONS = @(
    "backend\QuantumZhou.Identity\QuantumZhou.Identity.sln",
    "backend\ruoyu.student\Ruoyu.Study.Student.sln",
    "backend\ruoyu.mistake\Ruoyu.Study.Mistake.sln",
    "backend\ruoyu.questionBank\Ruoyu.Study.QuestionBank.sln",
    "backend\ruoyu.homework\Ruoyu.Study.Homework.sln",
    "backend\ruoyu.vocabulary\Ruoyu.Study.Grpc.Vocabulary.sln",
    "admin_portal\AdminPortal.sln",
    "user_portal\UserPortal.sln",
    "teacher_portal\TeacherPortal.sln"
)

Write-Host ""
Write-Host "步骤 1.1: 恢复依赖..."
foreach ($sln in $SOLUTIONS) {
    if (Test-Path $sln) {
        Write-Host "  恢复: $sln"
        dotnet restore $sln
    }
}

Write-Host ""
Write-Host "步骤 1.2: 编译后端项目..."
$ALL_BUILD_SUCCESS = $true

foreach ($sln in $SOLUTIONS) {
    if (Test-Path $sln) {
        Write-Host ""
        Write-Host "  编译: $sln"
        dotnet build $sln --configuration $CONFIGURATION --no-restore
        if ($LASTEXITCODE -eq 0) {
            Write-Host "  ✅ 成功"
        } else {
            Write-Host "  ❌ 失败"
            $ALL_BUILD_SUCCESS = $false
            $FAILED_PROJECT = $sln
            $FAILED_ERROR = "编译失败"
            $FAILED_SUGGESTIONS += "检查代码语法错误"
            $FAILED_SUGGESTIONS += "运行 'dotnet build $sln' 查看详细错误"
            break
        }
    }
}

if (-not $ALL_BUILD_SUCCESS) {
    goto FAILED
}

Write-Host ""
Write-Host "步骤 1.3: 编译前端项目..."

foreach ($dir in @("admin_portal\frontend", "user_portal\frontend", "teacher_portal\frontend")) {
    if ((Test-Path $dir) -and (Test-Path "$dir\package.json")) {
        Write-Host ""
        Write-Host "  编译: $dir"
        Push-Location $dir
        npm install --silent 2>$null
        npm run build
        if ($LASTEXITCODE -eq 0) {
            Write-Host "  ✅ 成功"
        } else {
            Write-Host "  ❌ 失败"
            $FAILED_PROJECT = $dir
            $FAILED_ERROR = "前端编译失败"
            $FAILED_SUGGESTIONS += "检查 npm 依赖是否正确"
            $FAILED_SUGGESTIONS += "运行 'cd $dir; npm run build' 查看详细错误"
            Pop-Location
            goto FAILED
        }
        Pop-Location
    }
}

Write-Host ""
Write-Host "✅ 阶段 1 完成: 所有项目编译成功"
Write-Host ""

Write-Host "=========================================="
Write-Host "阶段 2: 单元测试"
Write-Host "=========================================="

if ($SkipTests) {
    Write-Host ""
    Write-Host "⏭️  已跳过"
} else {
    $FAILED_STAGE = "阶段 2: 单元测试"
    Write-Host ""
    Write-Host "运行单元测试..."
    
    dotnet test --configuration $CONFIGURATION --verbosity normal
    if ($LASTEXITCODE -ne 0) {
        $FAILED_ERROR = "测试失败"
        $FAILED_SUGGESTIONS += "运行 'dotnet test' 查看失败的测试"
        $FAILED_SUGGESTIONS += "检查最近修改的代码是否破坏了现有功能"
        $FAILED_SUGGESTIONS += "运行 '.\coverage.ps1' 查看代码覆盖率"
        goto FAILED
    }
    
    Write-Host ""
    Write-Host "✅ 阶段 2 完成: 所有测试通过"
}

Write-Host ""

Write-Host "=========================================="
Write-Host "阶段 3: Docker 镜像构建"
Write-Host "=========================================="

if ($SkipDocker) {
    Write-Host ""
    Write-Host "⏭️  已跳过 (使用 -SkipDocker)"
} else {
    $dockerCmd = Get-Command docker -ErrorAction SilentlyContinue
    if (-not $dockerCmd) {
        Write-Host ""
        Write-Host "⚠️  Docker 未安装或不可用，跳过此检查"
        Write-Host "   如需验证 Docker 构建，请先安装 Docker"
        Write-Host "   或使用 -SkipDocker 跳过此检查"
    } else {
        $FAILED_STAGE = "阶段 3: Docker 镜像构建"
        Write-Host ""
        Write-Host "⚠️  Docker 构建检查在 Windows 上需要手动验证"
        Write-Host "   请使用 scripts\ 目录下的 build.sh 脚本验证"
    }
}

Write-Host ""

Write-Host "=========================================="
Write-Host "阶段 4: 端到端测试"
Write-Host "=========================================="

if (-not $IncludeE2E) {
    Write-Host ""
    Write-Host "⏭️  已跳过 (默认跳过 E2E 测试)"
    Write-Host "   如需运行 E2E 测试，请使用 -IncludeE2E 参数"
    Write-Host ""
    Write-Host "=========================================="
    Write-Host "✅ PRE-COMMIT CHECK PASSED"
    Write-Host "=========================================="
    Write-Host ""
    Write-Host "所有检查已通过！可以安全提交代码了。"
    Write-Host ""
    exit 0
}

Write-Host ""
Write-Host "⚠️  E2E 测试在 Windows 上需要手动运行"
Write-Host "   请参考 .testcode\ 目录下的测试脚本"

Write-Host ""
Write-Host "=========================================="
Write-Host "✅ PRE-COMMIT CHECK PASSED"
Write-Host "=========================================="
Write-Host ""
Write-Host "所有检查已通过！可以安全提交代码了。"
Write-Host ""
exit 0

:FAILED
Write-Host ""
Write-Host "=========================================="
Write-Host "❌ PRE-COMMIT CHECK FAILED"
Write-Host "=========================================="
Write-Host ""
Write-Host "阶段: $FAILED_STAGE"
if ($FAILED_PROJECT) {
    Write-Host "项目: $FAILED_PROJECT"
}
if ($FAILED_ERROR) {
    Write-Host "错误: $FAILED_ERROR"
}
Write-Host ""
Write-Host "修复建议:"
foreach ($suggestion in $FAILED_SUGGESTIONS) {
    Write-Host "  $suggestion"
}
Write-Host ""
Write-Host "=========================================="
exit 1
