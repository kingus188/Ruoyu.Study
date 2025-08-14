FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY . .
EXPOSE 20101
RUN mkdir /cer
VOLUME /cer
VOLUME /app/data
ENTRYPOINT ["dotnet", "Ruoyu.QrCodeGenerator.Host.dll"]