FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5005

ENV ASPNETCORE_URLS=http://+:5005
ENV HomeworkService__Address=http://ruoyu-homework:5008
ENV MistakeService__Address=http://ruoyu-mistake:5006

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /build

# 复制学生项目文件
COPY backend/ruoyu.student .

# 复制共享项目（解决 ProjectReference 找不到问题）
COPY backend/ruoyu.common /ruoyu.common/

# 复制作业和错题服务的 Contract 项目（解决 gRPC 客户端引用问题）
COPY backend/ruoyu.homework/src/Contract /ruoyu.homework/src/Contract/
COPY backend/ruoyu.mistake/src/Contract /ruoyu.mistake/src/Contract/

RUN dotnet restore "Ruoyu.Study.Student.sln"

RUN dotnet build "Ruoyu.Study.Student.sln" -c $BUILD_CONFIGURATION

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR "/build/src/Host"
RUN dotnet publish "Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5005/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
