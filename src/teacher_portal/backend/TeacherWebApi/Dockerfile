ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
FROM ${SDK_IMAGE} AS backend-build
WORKDIR /src

COPY src/teacher_portal/backend/TeacherWebApi/TeacherWebApi.csproj ./backend/TeacherWebApi/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/Ruoyu.Study.MistakeReviewBff.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/Ruoyu.Study.MistakeBff.HttpClients.csproj /ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/Ruoyu.Study.Consul.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/Ruoyu.Study.AdminConsole.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/Ruoyu.Study.LoginQuotes.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/Ruoyu.Study.Ai.Shared.csproj /ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
RUN dotnet restore "backend/TeacherWebApi/TeacherWebApi.csproj"

COPY src/teacher_portal/backend/TeacherWebApi/ ./backend/TeacherWebApi/
COPY src/ruoyu.common/backend/Ruoyu.Study.Common/ /ruoyu.common/backend/Ruoyu.Study.Common/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/ /ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ /ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/ /ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/ /ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/
COPY src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared/ /ruoyu.common/backend/Ruoyu.Study.Consul.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/ /ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/ /ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/
COPY src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared/ /ruoyu.common/backend/Ruoyu.Study.Ai.Shared/
RUN dotnet publish "backend/TeacherWebApi/TeacherWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM ${ASPNET_IMAGE} AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5004

ENTRYPOINT ["dotnet", "TeacherWebApi.dll"]
