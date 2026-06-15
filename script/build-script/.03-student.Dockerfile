FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5005

ENV ASPNETCORE_URLS=http://+:5005
ENV HomeworkService__Address=http://ruoyu-homework:5008
ENV MistakeService__Address=http://ruoyu-mistake:5006

RUN sed -i 's/deb.debian.org/mirrors.aliyun.com/g' /etc/apt/sources.list.d/debian.sources && \
    apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY src/services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj src/services/ruoyu.student/src/Contract/
COPY src/services/ruoyu.student/src/Database/Ruoyu.Study.Student.Database.csproj src/services/ruoyu.student/src/Database/
COPY src/services/ruoyu.student/src/Domain/Ruoyu.Study.Student.Domain.csproj src/services/ruoyu.student/src/Domain/
COPY src/services/ruoyu.student/src/Components/Ruoyu.Study.Student.Components.csproj src/services/ruoyu.student/src/Components/
COPY src/services/ruoyu.student/src/Service/Ruoyu.Study.Student.Service.csproj src/services/ruoyu.student/src/Service/
COPY src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj src/services/ruoyu.student/src/Host/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj src/services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.homework/src/Contract/Ruoyu.Study.Homework.Contract.csproj src/services/ruoyu.homework/src/Contract/
COPY src/services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj src/services/ruoyu.mistake/src/Contract/

RUN dotnet restore "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj"

COPY src/services/ruoyu.student/src src/services/ruoyu.student/src
COPY src/services/ruoyu.common/src src/services/ruoyu.common/src
COPY src/services/ruoyu.homework/src/Contract src/services/ruoyu.homework/src/Contract
COPY src/services/ruoyu.mistake/src/Contract src/services/ruoyu.mistake/src/Contract

RUN dotnet publish "src/services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD curl -f http://localhost:5005/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
