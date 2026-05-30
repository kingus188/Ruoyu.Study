
Write-Host "=== 开始运行代码覆盖率测试 ==="

$CONFIGURATION = "Release"
$COVERAGE_DIR = "coverage"

if (-not (Test-Path $COVERAGE_DIR)) {
    New-Item -ItemType Directory -Path $COVERAGE_DIR | Out-Null
}

$test_projects = @(
    "admin_portal/test/Admin.WebApi.Tests/Admin.WebApi.Tests.csproj",
    "backend/QuantumZhou.Identity/test/QuantumZhou.Identity.Tests.csproj",
    "backend/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj",
    "backend/ruoyu.mistake/test/Ruoyu.Study.Mistake.Domain.Tests/Ruoyu.Study.Mistake.Domain.Tests.csproj",
    "backend/ruoyu.questionBank/test/QuestionBank.Test.csproj",
    "backend/ruoyu.student/test/Ruoyu.Study.Student.Domain.Tests.csproj",
    "backend/ruoyu.vocabulary/test/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj",
    "backend/ruoyu.homework/test/Ruoyu.Study.Homework.Domain.Tests/Ruoyu.Study.Homework.Domain.Tests.csproj",
    "user_portal/test/WebApi.Tests/WebApi.Tests.csproj",
    "teacher_portal/test/TeacherWebApi.Tests/TeacherWebApi.Tests.csproj"
)

$solutions = @(
    "admin_portal/AdminPortal.sln",
    "backend/QuantumZhou.Identity/QuantumZhou.Identity.sln",
    "backend/ruoyu.homework/Ruoyu.Study.Homework.sln",
    "backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln",
    "backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln",
    "backend/ruoyu.student/Ruoyu.Study.Student.sln",
    "backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln",
    "user_portal/UserPortal.sln",
    "teacher_portal/TeacherPortal.sln"
)

Write-Host "=== 恢复依赖 ==="
foreach ($sln in $solutions) {
    if (Test-Path $sln) {
        dotnet restore $sln
    }
}

Write-Host "=== 构建项目 ==="
foreach ($sln in $solutions) {
    if (Test-Path $sln) {
        dotnet build $sln --configuration $CONFIGURATION --no-restore
    }
}

Write-Host "=== 安装必要的工具 ==="
try {
    $null = Get-Command reportgenerator -ErrorAction Stop
} catch {
    Write-Host "正在安装 ReportGenerator..."
    dotnet tool install --global dotnet-reportgenerator-globaltool
    $env:PATH += ";$env:USERPROFILE\.dotnet\tools"
}

Write-Host "=== 运行测试并收集覆盖率 ==="
foreach ($project in $test_projects) {
    if (Test-Path $project) {
        $project_name = [System.IO.Path]::GetFileNameWithoutExtension($project)
        Write-Host "正在运行测试: $project_name"
        dotnet test $project `
            --configuration $CONFIGURATION `
            --no-build `
            --verbosity normal `
            --collect:"XPlat Code Coverage" `
            --results-directory "$COVERAGE_DIR/$project_name"
    }
}

Write-Host "=== 生成覆盖率报告 ==="
reportgenerator `
    -reports:"$COVERAGE_DIR/**/coverage.cobertura.xml" `
    -targetdir:"$COVERAGE_DIR/report" `
    -reporttypes:Html;Cobertura

Write-Host "=== 代码覆盖率测试完成 ==="
Write-Host "报告已生成在: $COVERAGE_DIR/report/index.html"
