FROM mcr.microsoft.com/dotnet/sdk:6.0 as build-env
WORKDIR /app
COPY . .
EXPOSE 8001
VOLUME /app/Data
ENTRYPOINT ["dotnet", "Ruoyu.Distribution.WebApi.dll"]