FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY . .
EXPOSE 8001
VOLUME /app/data
ENTRYPOINT ["dotnet", "Ruoyu.Distribution.WebApi.dll"]