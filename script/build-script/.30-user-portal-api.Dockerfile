FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/user_portal/backend/WebApi.csproj ./backend/
COPY src/services/QuantumZhou.Identity/backend/Contract/QuantumZhou.Identity.Contract.csproj /services/QuantumZhou.Identity/backend/Contract/
COPY src/services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj /services/ruoyu.student/src/Contract/
COPY src/services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /services/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet restore "backend/WebApi.csproj"

COPY src/user_portal/backend/ ./backend/
COPY src/services/QuantumZhou.Identity/backend/Contract/ /services/QuantumZhou.Identity/backend/Contract/
COPY src/services/ruoyu.student/src/Contract/ /services/ruoyu.student/src/Contract/
COPY src/services/ruoyu.mistake/src/Contract/ /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/ /services/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet publish "backend/WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .
RUN sed -i 's/deb.debian.org/mirrors.aliyun.com/g' /etc/apt/sources.list.d/debian.sources && \
    apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

EXPOSE 5003
ENV ASPNETCORE_URLS=http://+:5003

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD curl -f http://localhost:5003/health || exit 1

ENTRYPOINT ["dotnet", "WebApi.dll"]
