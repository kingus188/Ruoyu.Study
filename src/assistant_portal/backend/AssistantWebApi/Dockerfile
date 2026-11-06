ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
# ========== Stage 1: Build & Publish Backend ==========
FROM ${SDK_IMAGE} AS backend-build
WORKDIR /src

COPY src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj ./src/assistant_portal/backend/AssistantWebApi/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj ./src/ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/Ruoyu.Study.MistakeReviewBff.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/Ruoyu.Study.MistakeBff.HttpClients.csproj ./src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/Ruoyu.Study.AdminConsole.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/Ruoyu.Study.LoginQuotes.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/Ruoyu.Study.Ai.Shared.csproj ./src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
RUN dotnet restore "src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj"

COPY src/assistant_portal/backend/ ./src/assistant_portal/backend/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/ ./src/ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/ ./src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/ ./src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
# Keep the source-linked validator and embedded contract at their project-relative paths.
COPY src/services/ruoyu.mistake/src/Service/Contracts/MistakeHttpContract.cs ./src/services/ruoyu.mistake/src/Service/Contracts/
COPY src/services/ruoyu.mistake/docs/Integration/mistake-http-v1.json ./src/services/ruoyu.mistake/docs/Integration/
COPY src/services/ruoyu.mistake/docs/Integration/mistake-http-v2.json ./src/services/ruoyu.mistake/docs/Integration/
COPY src/services/ruoyu.mistake/docs/Integration/mistake-http-v3.json ./src/services/ruoyu.mistake/docs/Integration/
RUN dotnet publish "src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 2: Runtime ==========
FROM ${ASPNET_IMAGE} AS final

WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5021

ENTRYPOINT ["dotnet", "AssistantWebApi.dll"]
