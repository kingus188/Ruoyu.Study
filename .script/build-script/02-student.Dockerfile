FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5005

ENV ASPNETCORE_URLS=http://+:5005
ENV HomeworkService__Address=http://ruoyu-homework:5008
ENV MistakeService__Address=http://ruoyu-mistake:5006

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj services/ruoyu.student/src/Contract/
COPY services/ruoyu.student/src/Database/Ruoyu.Study.Student.Database.csproj services/ruoyu.student/src/Database/
COPY services/ruoyu.student/src/Domain/Ruoyu.Study.Student.Domain.csproj services/ruoyu.student/src/Domain/
COPY services/ruoyu.student/src/Components/Ruoyu.Study.Student.Components.csproj services/ruoyu.student/src/Components/
COPY services/ruoyu.student/src/Service/Ruoyu.Study.Student.Service.csproj services/ruoyu.student/src/Service/
COPY services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj services/ruoyu.student/src/Host/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj services/ruoyu.common/src/Ruoyu.Study.Common/
COPY services/ruoyu.homework/src/Contract/Ruoyu.Study.Homework.Contract.csproj services/ruoyu.homework/src/Contract/
COPY services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj services/ruoyu.mistake/src/Contract/

RUN dotnet restore "services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj"

COPY services/ruoyu.student/src services/ruoyu.student/src
COPY services/ruoyu.common/src services/ruoyu.common/src
COPY services/ruoyu.homework/src/Contract services/ruoyu.homework/src/Contract
COPY services/ruoyu.mistake/src/Contract services/ruoyu.mistake/src/Contract

RUN dotnet publish "services/ruoyu.student/src/Host/Ruoyu.Study.Student.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5005/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
