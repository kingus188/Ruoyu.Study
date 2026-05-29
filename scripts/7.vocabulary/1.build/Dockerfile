FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5008
ENV ASPNETCORE_URLS=http://+:5008

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY backend/Ruoyu.Study.Grpc.Vocabulary .
COPY backend/ruoyu.common /ruoyu.common/

RUN dotnet restore "Ruoyu.Study.Grpc.Vocabulary.sln"

RUN dotnet build "Ruoyu.Study.Grpc.Vocabulary.sln" -c $BUILD_CONFIGURATION

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR "/src/src/Host"
RUN dotnet publish "Ruoyu.Study.Vocabulary.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5008/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]
