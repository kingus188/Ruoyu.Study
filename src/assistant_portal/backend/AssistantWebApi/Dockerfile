# ========== Stage 1: Build & Publish Backend ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj ./src/assistant_portal/backend/AssistantWebApi/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj ./src/services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/Ruoyu.Study.MistakeReviewBff.Shared.csproj ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj ./src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/Ruoyu.Study.MistakeBff.GrpcClients.csproj ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/
COPY src/services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj ./src/services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj ./src/services/ruoyu.student/src/Contract/
RUN dotnet restore "src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj"

COPY src/assistant_portal/backend/ ./src/assistant_portal/backend/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/ ./src/services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/ ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/ ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/ ./src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/ ./src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/
COPY src/services/ruoyu.mistake/src/Contract/ ./src/services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.student/src/Contract/ ./src/services/ruoyu.student/src/Contract/
RUN dotnet publish "src/assistant_portal/backend/AssistantWebApi/AssistantWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ========== Stage 2: Runtime ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final

WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5021
ENV ASPNETCORE_URLS=http://+:5021

ENTRYPOINT ["dotnet", "AssistantWebApi.dll"]
