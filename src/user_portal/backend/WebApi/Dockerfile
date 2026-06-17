FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY src/user_portal/backend/WebApi/WebApi.csproj ./backend/WebApi/
COPY src/services/QuantumZhou.Identity/backend/Contract/QuantumZhou.Identity.Contract.csproj /services/QuantumZhou.Identity/backend/Contract/
COPY src/services/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj /services/ruoyu.student/src/Contract/
COPY src/services/ruoyu.mistake/src/Contract/Ruoyu.Study.Mistake.Contract.csproj /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/Ruoyu.Study.Common.csproj /services/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet restore "backend/WebApi/WebApi.csproj"

COPY src/user_portal/backend/WebApi/ ./backend/WebApi/
COPY src/services/QuantumZhou.Identity/backend/Contract/ /services/QuantumZhou.Identity/backend/Contract/
COPY src/services/ruoyu.student/src/Contract/ /services/ruoyu.student/src/Contract/
COPY src/services/ruoyu.mistake/src/Contract/ /services/ruoyu.mistake/src/Contract/
COPY src/services/ruoyu.common/src/Ruoyu.Study.Common/ /services/ruoyu.common/src/Ruoyu.Study.Common/
RUN dotnet publish "backend/WebApi/WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5003
ENV ASPNETCORE_URLS=http://+:5003

ENTRYPOINT ["dotnet", "WebApi.dll"]
