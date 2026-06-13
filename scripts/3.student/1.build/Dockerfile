FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5005

ENV ASPNETCORE_URLS=http://+:5005
ENV HomeworkService__Address=http://ruoyu-homework:5008
ENV MistakeService__Address=http://ruoyu-mistake:5006

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# 复制 csproj 文件用于 restore（层缓存优化）
COPY backend/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj backend/ruoyu.student/src/Contract/
COPY backend/ruoyu.student/src/Database/Ruoyu.Study.Student.Database.csproj backend/ruoyu.student/src/Database/
COPY backend/ruoyu.student/src/Domain/Ruoyu.Study.Student.Domain.csproj backend/ruoyu.student/src/Domain/
COPY backend/ruoyu.student/src/Components/Ruoyu.Study.Student.Components.csproj backend/ruoyu.student/src/Components/
COPY backend/ruoyu.student/src/Service/Ruoyu.Study.Student.Service.csproj backend/ruoyu.student/src/Service/
COPY backend/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj backend/ruoyu.student/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj backend/ruoyu.common/src/Ruoyu.Study.Common/
COPY backend/ruoyu.homework/src/Contract/Ruoyu.Study.Homework.Contract.csproj backend/ruoyu.homework/src/Contract/
COPY backend/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj backend/ruoyu.mistake/src/Contract/

RUN dotnet restore "backend/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj"

# 复制源码
COPY backend/ruoyu.student/src backend/ruoyu.student/src
COPY backend/ruoyu.common/src backend/ruoyu.common/src
COPY backend/ruoyu.homework/src/Contract backend/ruoyu.homework/src/Contract
COPY backend/ruoyu.mistake/src/Contract backend/ruoyu.mistake/src/Contract

RUN dotnet publish "backend/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5005/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
