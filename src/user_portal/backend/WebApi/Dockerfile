FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/user_portal/backend/WebApi/WebApi.csproj ./backend/WebApi/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/Ruoyu.Study.MistakeBff.HttpClients.csproj /ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
RUN dotnet restore "backend/WebApi/WebApi.csproj"

COPY src/user_portal/backend/WebApi/ ./backend/WebApi/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/ /ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ /ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/ /ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/ /ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/ /ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
RUN dotnet publish "backend/WebApi/WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5003

ENTRYPOINT ["dotnet", "WebApi.dll"]
