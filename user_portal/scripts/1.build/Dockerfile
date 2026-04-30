FROM node:20-alpine AS frontend-build
WORKDIR /frontend
COPY user_portal/frontend/package*json ./
RUN npm ci
COPY user_portal/frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /src

COPY user_portal/UserPortal.sln .
COPY user_portal/backend/WebApi.csproj ./backend/
# Keep cross-repo contract paths at /backend/... so project references resolve exactly as on disk.
COPY backend/QuantumZhou.Identity/backend/Contract/QuantumZhou.Identity.Contract.csproj /backend/QuantumZhou.Identity/backend/Contract/
COPY backend/ruoyu.student/src/Contract/Ruoyu.Study.Student.Contract.csproj /backend/ruoyu.student/src/Contract/
RUN dotnet restore "UserPortal.sln"

COPY user_portal/backend/ ./backend/
COPY backend/QuantumZhou.Identity/backend/Contract/ /backend/QuantumZhou.Identity/backend/Contract/
COPY backend/ruoyu.student/src/Contract/ /backend/ruoyu.student/src/Contract/
COPY --from=frontend-build /frontend/dist ./backend/wwwroot
RUN dotnet publish "backend/WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=backend-build /app/publish .

EXPOSE 5003
ENV ASPNETCORE_URLS=http://+:5003

HEALTHCHECK --interval=30s --timeout=3s --start-period=60s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:5003/health || exit 1

ENTRYPOINT ["dotnet", "WebApi.dll"]
