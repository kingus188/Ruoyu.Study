FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5006
EXPOSE 5007

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY backend/ruoyu.mistake .
COPY backend/ruoyu.common /ruoyu.common/
COPY backend/ruoyu.student/src/Contract /ruoyu.student/src/Contract/

RUN dotnet restore "Ruoyu.Study.Mistake.sln"

RUN dotnet build "Ruoyu.Study.Mistake.sln" -c $BUILD_CONFIGURATION

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
WORKDIR "/src/src/Host"
RUN dotnet publish "Ruoyu.Study.Mistake.Host.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5007/ || exit 1

ENTRYPOINT ["dotnet", "Ruoyu.Study.Mistake.Host.dll"]
