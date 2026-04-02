FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 50051

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Ruoyu.Study.Student.Host/Ruoyu.Study.Student.Host.csproj", "Ruoyu.Study.Student.Host/"]
COPY ["Ruoyu.Study.Student.Service/Ruoyu.Study.Student.Service.csproj", "Ruoyu.Study.Student.Service/"]
COPY ["Ruoyu.Study.Student.Domain/Ruoyu.Study.Student.Domain.csproj", "Ruoyu.Study.Student.Domain/"]
COPY ["Ruoyu.Study.Student.Infra.Database/Ruoyu.Study.Student.Infra.Database.csproj", "Ruoyu.Study.Student.Infra.Database/"]
COPY ["Ruoyu.Study.Student.Contract/Ruoyu.Study.Student.Contract.csproj", "Ruoyu.Study.Student.Contract/"]
RUN dotnet restore "Ruoyu.Study.Student.Host/Ruoyu.Study.Student.Host.csproj"
COPY . .
WORKDIR "/src/Ruoyu.Study.Student.Host"
RUN dotnet build "Ruoyu.Study.Student.Host.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Ruoyu.Study.Student.Host.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Ruoyu.Study.Student.Host.dll"]
