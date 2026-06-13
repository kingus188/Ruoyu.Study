FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5008
ENV ASPNETCORE_URLS=http://+:5008

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY services/ruoyu.vocabulary/src/Contract/Ruoyu.Study.Vocabulary.Contract.csproj services/ruoyu.vocabulary/src/Contract/
COPY services/ruoyu.vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj services/ruoyu.vocabulary/src/Database/
COPY services/ruoyu.vocabulary/src/Domain/Ruoyu.Study.Vocabulary.Domain.csproj services/ruoyu.vocabulary/src/Domain/
COPY services/ruoyu.vocabulary/src/Service/Ruoyu.Study.Vocabulary.Service.csproj services/ruoyu.vocabulary/src/Service/
COPY services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj services/ruoyu.vocabulary/src/Host/
COPY services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj services/ruoyu.common/src/Ruoyu.Study.Common/

RUN dotnet restore "services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj"

COPY services/ruoyu.vocabulary/src/ services/ruoyu.vocabulary/src/
COPY services/ruoyu.common/ services/ruoyu.common/

RUN dotnet publish "services/ruoyu.vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5008/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]
