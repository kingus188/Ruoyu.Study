FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY teacher_portal/TeacherPortal.sln .
COPY teacher_portal/backend/TeacherWebApi.csproj ./backend/
COPY backend/QuantumZhou.Identity/backend/Contract/QuantumZhou.Identity.Contract.csproj /backend/QuantumZhou.Identity/backend/Contract/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /backend/ruoyu.common/src/Ruoyu.Study.Common/
COPY backend/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj /backend/ruoyu.mistake/src/Contract/
COPY backend/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj /backend/ruoyu.student/src/Contract/
RUN dotnet restore "TeacherPortal.sln"

COPY teacher_portal/backend/ ./backend/
COPY backend/QuantumZhou.Identity/backend/Contract/ /backend/QuantumZhou.Identity/backend/Contract/
COPY backend/ruoyu.common/src/Ruoyu.Study.Common/ /backend/ruoyu.common/src/Ruoyu.Study.Common/
COPY backend/ruoyu.mistake/src/Contract/ /backend/ruoyu.mistake/src/Contract/
COPY backend/ruoyu.student/src/Contract/ /backend/ruoyu.student/src/Contract/
RUN dotnet publish "backend/TeacherWebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5004
ENV ASPNETCORE_URLS=http://+:5004

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5004/health || exit 1

ENTRYPOINT ["dotnet", "TeacherWebApi.dll"]
