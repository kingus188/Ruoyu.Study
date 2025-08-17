FROM mcr.microsoft.com/dotnet/aspnet:6.0 AS base
RUN sed -i 's/deb.debian.org/mirrors.tuna.tsinghua.edu.cn/g' /etc/apt/sources.list
RUN apt-get update && \
    apt-get install -y --no-install-recommends \
        libfontconfig1 \
        libgl1-mesa-glx \
        libx11-6 \
        fonts-liberation \
        && rm -rf /var/lib/apt/lists/*
ENV LD_LIBRARY_PATH=/usr/lib/x86_64-linux-gnu
WORKDIR /app
COPY . .
EXPOSE 8001
VOLUME /app/data
ENTRYPOINT ["dotnet", "Ruoyu.Distribution.WebApi.dll"]