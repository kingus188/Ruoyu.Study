FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5007
ENV ASPNETCORE_URLS=http://+:5007

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY backend/ruoyu.questionBank/src/Contract/Ruoyu.Study.QuestionBank.Contract.csproj backend/ruoyu.questionBank/src/Contract/
COPY backend/ruoyu.questionBank/src/Database/Ruoyu.Study.QuestionBank.Database.csproj backend/ruoyu.questionBank/src/Database/
COPY backend/ruoyu.questionBank/src/Domain/Ruoyu.Study.QuestionBank.Domain.csproj backend/ruoyu.questionBank/src/Domain/
COPY backend/ruoyu.questionBank/src/Service/Ruoyu.Study.QuestionBank.Service.csproj backend/ruoyu.questionBank/src/Service/
COPY backend/ruoyu.questionBank/src/Host/Ruoyu.Study.QuestionBank.Host.csproj backend/ruoyu.questionBank/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj backend/ruoyu.common/src/Ruoyu.Study.Common/

RUN dotnet restore "backend/ruoyu.questionBank/src/Host/Ruoyu.Study.QuestionBank.Host.csproj"

COPY backend/ruoyu.questionBank/src/ backend/ruoyu.questionBank/src/
COPY backend/ruoyu.common/src/ backend/ruoyu.common/src/

RUN dotnet publish "backend/ruoyu.questionBank/src/Host/Ruoyu.Study.QuestionBank.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5007/health || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.QuestionBank.Host.dll"]
