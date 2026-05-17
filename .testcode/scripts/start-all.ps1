$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$DataDir = Join-Path $RepoRoot ".testcode\data"

$env:DOTNET_ENVIRONMENT = "Development"

Write-Host "=== Starting MockS3Server ===" -ForegroundColor Cyan
$mockS3Project = Join-Path $RepoRoot ".testcode\src\Ruoyu.Study.MockS3Server\Ruoyu.Study.MockS3Server.csproj"
Start-Process -FilePath "dotnet" -ArgumentList "run","--project",$mockS3Project,"--","--DataRoot",(Join-Path $DataDir "oss") -WindowStyle Normal
Start-Sleep -Seconds 2

Write-Host "=== Starting all services (SQLite + MockS3Server) ===" -ForegroundColor Cyan
Write-Host "Data directory: $DataDir" -ForegroundColor Gray
Write-Host ""

$services = @(
    @{ Name = "identity";    Project = "backend\QuantumZhou.Identity\backend\Host\QuantumZhou.Identity.Host.csproj" },
    @{ Name = "homework";    Project = "backend\ruoyu.homework\src\Host\Ruoyu.Study.Homework.Host.csproj" },
    @{ Name = "questionbank"; Project = "backend\ruoyu.questionBank\src\Host\Ruoyu.Study.QuestionBank.Host.csproj" },
    @{ Name = "vocabulary";  Project = "backend\ruoyu.vocabulary\src\Host\Ruoyu.Study.Vocabulary.Host.csproj" },
    @{ Name = "student";     Project = "backend\ruoyu.student\src\Host\Ruoyu.Study.Student.Host.csproj" },
    @{ Name = "mistake";     Project = "backend\ruoyu.mistake\src\Host\Ruoyu.Study.Mistake.Host.csproj" },
    @{ Name = "teacher";     Project = "teacher_portal\backend\TeacherWebApi.csproj" },
    @{ Name = "user";        Project = "user_portal\backend\WebApi.csproj" },
    @{ Name = "admin";       Project = "admin_portal\backend\Admin.WebApi.csproj" }
)

foreach ($svc in $services) {
    $projectPath = Join-Path $RepoRoot $svc.Project
    if (-not (Test-Path $projectPath)) {
        Write-Host "[SKIP] $($svc.Name): project not found at $projectPath" -ForegroundColor Yellow
        continue
    }
    Write-Host "[START] $($svc.Name)..." -ForegroundColor Green
    Start-Process -FilePath "dotnet" -ArgumentList "run","--project",$projectPath -WorkingDirectory $RepoRoot -WindowStyle Normal
    Start-Sleep -Milliseconds 500
}

Write-Host ""
Write-Host "All services launched. Check individual terminal windows for output." -ForegroundColor Cyan
Write-Host "MockS3Server is running on http://localhost:8333" -ForegroundColor Cyan
Write-Host "Press Ctrl+C in each terminal to stop a service." -ForegroundColor Gray
