FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/teacher_portal/backend/TeacherWebApi/TeacherWebApi.csproj ./backend/TeacherWebApi/
COPY src/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /ruoyu.common/src/Ruoyu.Study.Common/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/Ruoyu.Study.MistakeReviewBff.Shared.csproj /ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj /ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj /ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeBff.HttpClients/Ruoyu.Study.MistakeBff.HttpClients.csproj /ruoyu.common/src/Ruoyu.Study.MistakeBff.HttpClients/
RUN dotnet restore "backend/TeacherWebApi/TeacherWebApi.csproj"

COPY src/teacher_portal/backend/TeacherWebApi/ ./backend/TeacherWebApi/
COPY src/ruoyu.common/src/Ruoyu.Study.Common/ /ruoyu.common/src/Ruoyu.Study.Common/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/ /ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/ /ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/ /ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/ruoyu.common/src/Ruoyu.Study.MistakeBff.HttpClients/ /ruoyu.common/src/Ruoyu.Study.MistakeBff.HttpClients/
RUN dotnet publish "backend/TeacherWebApi/TeacherWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5004
ENV ASPNETCORE_URLS=http://+:5004

ENTRYPOINT ["dotnet", "TeacherWebApi.dll"]
