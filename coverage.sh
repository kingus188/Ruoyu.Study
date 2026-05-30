#!/bin/bash

set -e

CONFIGURATION=Release
COVERAGE_DIR=coverage

echo "=== 开始运行代码覆盖率测试 ==="

mkdir -p $COVERAGE_DIR

declare -a test_projects=(
  "admin_portal/test/Admin.WebApi.Tests/Admin.WebApi.Tests.csproj"
  "backend/QuantumZhou.Identity/test/QuantumZhou.Identity.Tests.csproj"
  "backend/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj"
  "backend/ruoyu.mistake/test/Ruoyu.Study.Mistake.Domain.Tests/Ruoyu.Study.Mistake.Domain.Tests.csproj"
  "backend/ruoyu.questionBank/test/QuestionBank.Test.csproj"
  "backend/ruoyu.student/test/Ruoyu.Study.Student.Domain.Tests.csproj"
  "backend/ruoyu.vocabulary/test/Ruoyu.Study.Vocabulary.Domain.Tests/Ruoyu.Study.Vocabulary.Domain.Tests.csproj"
  "backend/ruoyu.homework/test/Ruoyu.Study.Homework.Domain.Tests/Ruoyu.Study.Homework.Domain.Tests.csproj"
  "user_portal/test/WebApi.Tests/WebApi.Tests.csproj"
  "teacher_portal/test/TeacherWebApi.Tests/TeacherWebApi.Tests.csproj"
)

echo "=== 恢复依赖 ==="
for sln in admin_portal/AdminPortal.sln backend/QuantumZhou.Identity/QuantumZhou.Identity.sln backend/ruoyu.homework/Ruoyu.Study.Homework.sln backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln backend/ruoyu.student/Ruoyu.Study.Student.sln backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln user_portal/UserPortal.sln teacher_portal/TeacherPortal.sln; do
  if [ -f "$sln" ]; then
    dotnet restore "$sln"
  fi
done

echo "=== 构建项目 ==="
for sln in admin_portal/AdminPortal.sln backend/QuantumZhou.Identity/QuantumZhou.Identity.sln backend/ruoyu.homework/Ruoyu.Study.Homework.sln backend/ruoyu.mistake/Ruoyu.Study.Mistake.sln backend/ruoyu.questionBank/Ruoyu.Study.QuestionBank.sln backend/ruoyu.student/Ruoyu.Study.Student.sln backend/ruoyu.vocabulary/Ruoyu.Study.Grpc.Vocabulary.sln user_portal/UserPortal.sln teacher_portal/TeacherPortal.sln; do
  if [ -f "$sln" ]; then
    dotnet build "$sln" --configuration $CONFIGURATION --no-restore
  fi
done

echo "=== 安装必要的工具 ==="
if ! command -v reportgenerator &> /dev/null; then
  echo "正在安装 ReportGenerator..."
  dotnet tool install --global dotnet-reportgenerator-globaltool
  export PATH="$PATH:$HOME/.dotnet/tools"
fi

echo "=== 运行测试并收集覆盖率 ==="
for project in "${test_projects[@]}"; do
  if [ -f "$project" ]; then
    project_name=$(basename "$project" .csproj)
    echo "正在运行测试: $project_name"
    dotnet test "$project" \
      --configuration $CONFIGURATION \
      --no-build \
      --verbosity normal \
      --collect:"XPlat Code Coverage" \
      --results-directory $COVERAGE_DIR/"$project_name"
  fi
done

echo "=== 生成覆盖率报告 ==="
reportgenerator \
  -reports:$COVERAGE_DIR/**/coverage.cobertura.xml \
  -targetdir:$COVERAGE_DIR/report \
  -reporttypes:Html;Cobertura

echo "=== 代码覆盖率测试完成 ==="
echo "报告已生成在: $COVERAGE_DIR/report/index.html"
