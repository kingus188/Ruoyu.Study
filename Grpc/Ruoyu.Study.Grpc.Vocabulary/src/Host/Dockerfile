FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY . .
EXPOSE 20100
RUN mkdir /cer
VOLUME /cer
VOLUME /app/data
ENTRYPOINT ["dotnet", "Ruoyu.Study.Vocabulary.Host.dll"]