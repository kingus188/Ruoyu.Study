FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/teacher_portal/backend/TeacherWebApi/TeacherWebApi.csproj ./backend/TeacherWebApi/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/Ruoyu.Study.MistakeReviewBff.Shared.csproj /services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/Ruoyu.Study.MistakeUploadBff.Shared.csproj /services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/Ruoyu.Study.PortalAuthBff.Shared.csproj /services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/Ruoyu.Study.MistakeBff.GrpcClients.csproj /services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/
COPY src/services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj /services/ruoyu.student/src/Contract/
RUN dotnet restore "backend/TeacherWebApi/TeacherWebApi.csproj"

COPY src/teacher_portal/backend/TeacherWebApi/ ./backend/TeacherWebApi/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/ /services/ruoyu.common/src/Ruoyu.Study.Common/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/ /services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/ /services/ruoyu.common/src/Ruoyu.Study.MistakeUploadBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/ /services/ruoyu.common/src/Ruoyu.Study.PortalAuthBff.Shared/
COPY src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/ /services/ruoyu.common/src/Ruoyu.Study.MistakeBff.GrpcClients/
COPY src/services/ruoyu.mistake/src/Contract/ /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.student/src/Contract/ /services/ruoyu.student/src/Contract/
RUN dotnet publish "backend/TeacherWebApi/TeacherWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5004
ENV ASPNETCORE_URLS=http://+:5004

ENTRYPOINT ["dotnet", "TeacherWebApi.dll"]
