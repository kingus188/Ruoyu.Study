FROM mcr.microsoft.com/dotnet/aspnet:8.0

RUN rm -rf /etc/apt/sources.list.d/* && \
    cat > /etc/apt/sources.list <<EOF
deb https://mirrors.tuna.tsinghua.edu.cn/debian/ bookworm main contrib non-free
deb https://mirrors.tuna.tsinghua.edu.cn/debian/ bookworm-updates main contrib non-free
deb https://mirrors.tuna.tsinghua.edu.cn/debian-security/ bookworm-security main contrib non-free
EOF

RUN apt-get update && \
    apt-get install -y --no-install-recommends \
        libfontconfig1 \
        libfreetype6 \
        libpng16-16 \
        libjpeg62-turbo \
        libgl1-mesa-glx \
        libharfbuzz0b && \
    apt-get clean && rm -rf /var/lib/apt/lists/*

ENV LD_LIBRARY_PATH=/usr/lib/x86_64-linux-gnu:/app

WORKDIR /app
COPY . .
EXPOSE 20101
RUN mkdir /cer
VOLUME /cer
VOLUME /app/data
ENTRYPOINT ["dotnet", "Ruoyu.QrCodeGenerator.Host.dll"]