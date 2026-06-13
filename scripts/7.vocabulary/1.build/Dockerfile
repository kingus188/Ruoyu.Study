FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5008
ENV ASPNETCORE_URLS=http://+:5008

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/Contract/Ruoyu.Study.Vocabulary.Contract.csproj backend/Ruoyu.Study.Grpc.Vocabulary/src/Contract/
COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/Database/Ruoyu.Study.Vocabulary.Database.csproj backend/Ruoyu.Study.Grpc.Vocabulary/src/Database/
COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/Domain/Ruoyu.Study.Vocabulary.Domain.csproj backend/Ruoyu.Study.Grpc.Vocabulary/src/Domain/
COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/Service/Ruoyu.Study.Vocabulary.Service.csproj backend/Ruoyu.Study.Grpc.Vocabulary/src/Service/
COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj backend/Ruoyu.Study.Grpc.Vocabulary/src/Host/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj backend/ruoyu.common/src/Ruoyu.Study.Common/

RUN dotnet restore "backend/Ruoyu.Study.Grpc.Vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj"

COPY backend/Ruoyu.Study.Grpc.Vocabulary/src/ backend/Ruoyu.Study.Grpc.Vocabulary/src/
COPY backend/ruoyu.common/ backend/ruoyu.common/

RUN dotnet publish "backend/Ruoyu.Study.Grpc.Vocabulary/src/Host/Ruoyu.Study.Vocabulary.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5008/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]
