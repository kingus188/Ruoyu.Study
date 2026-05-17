param(
    [Parameter(Mandatory=$true)]
    [string]$Name
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

$serviceMap = @{
    "identity"     = "backend\QuantumZhou.Identity\backend\Host\QuantumZhou.Identity.Host.csproj"
    "homework"     = "backend\ruoyu.homework\src\Host\Ruoyu.Study.Homework.Host.csproj"
    "questionbank" = "backend\ruoyu.questionBank\src\Host\Ruoyu.Study.QuestionBank.Host.csproj"
    "vocabulary"   = "backend\ruoyu.vocabulary\src\Host\Ruoyu.Study.Vocabulary.Host.csproj"
    "student"      = "backend\ruoyu.student\src\Host\Ruoyu.Study.Student.Host.csproj"
    "mistake"      = "backend\ruoyu.mistake\src\Host\Ruoyu.Study.Mistake.Host.csproj"
    "teacher"      = "teacher_portal\backend\TeacherWebApi.csproj"
    "user"         = "user_portal\backend\WebApi.csproj"
    "admin"        = "admin_portal\backend\Admin.WebApi.csproj"
}

if (-not $serviceMap.ContainsKey($Name)) {
    Write-Host "Unknown service: $Name" -ForegroundColor Red
    Write-Host "Available: $($serviceMap.Keys -join ', ')" -ForegroundColor Gray
    exit 1
}

$projectPath = Join-Path $RepoRoot $serviceMap[$Name]
$env:DOTNET_ENVIRONMENT = "Development"

Write-Host "Starting $Name..." -ForegroundColor Green
dotnet run --project $projectPath
