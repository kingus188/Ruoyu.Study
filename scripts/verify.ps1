Write-Host "=========================================="
Write-Host "本地代码验证 (无需 Docker)"
Write-Host "=========================================="

$SCRIPT_DIR = Split-Path -Parent $MyInvocation.MyCommand.Path
$REPO_ROOT = Split-Path -Parent $SCRIPT_DIR
Set-Location $REPO_ROOT

$CONFIGURATION = "Release"

# 所有需要验证的解决方案
$SOLUTIONS = @(
    "backend/QuantumZhou.Identity/QuantumZhou.Identity.sln",
    "backend/ruoyu.student/Ruoyu.Study.Student.sln",
    "backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln",
    "backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln",
    "backend/ruoyu.homework/Ruoyu.Study.Homework.sln",
    "backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln",
    "admin_portal/AdminPortal.sln",
    "user_portal/UserPortal.sln",
    "teacher_portal/TeacherPortal.sln"
)

# 先统一 restore
Write-Host ""
Write-Host "步骤1: 恢复依赖..."
foreach ($sln in $SOLUTIONS) {
    if (Test-Path $sln) {
        Write-Host "  恢复: $sln"
        dotnet restore $sln
    }
}

# 验证编译
Write-Host ""
Write-Host "步骤2: 验证编译..."
$ALL_SUCCESS = $true
$FAILED = @()

foreach ($sln in $SOLUTIONS) {
    if (Test-Path $sln) {
        Write-Host ""
        Write-Host "=========================================="
        Write-Host "验证: $sln"
        Write-Host "=========================================="
        
        dotnet build $sln --configuration $CONFIGURATION --no-restore
        if ($LASTEXITCODE -eq 0) {
            Write-Host "✅ $sln: 编译成功"
        } else {
            Write-Host "❌ $sln: 编译失败"
            $ALL_SUCCESS = $false
            $FAILED += $sln
        }
    }
}

# 结果总结
Write-Host ""
Write-Host "=========================================="
Write-Host "验证结果总结"
Write-Host "=========================================="

if ($ALL_SUCCESS) {
    Write-Host "✅ 所有项目编译成功！"
    Write-Host ""
    Write-Host "现在可以安全使用 scripts/ 里的 Docker build 脚本了。"
    exit 0
} else {
    Write-Host "❌ 以下项目编译失败："
    foreach ($sln in $FAILED) {
        Write-Host "  - $sln"
    }
    Write-Host ""
    Write-Host "请先修复编译错误，再使用 Docker build。"
    exit 1
}
