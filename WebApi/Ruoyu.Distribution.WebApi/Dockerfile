FROM mcr.microsoft.com/dotnet/aspnet:6.0 AS base
WORKDIR /app
COPY . .
EXPOSE 8001
VOLUME /app/Data
ENTRYPOINT ["dotnet", "Ruoyu.Distribution.WebApi.dll"]