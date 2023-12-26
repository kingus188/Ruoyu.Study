#! /bin/sh
docker run --name=ruoyu.webapi \
        -p 8001:8001 \
        --restart=always \
        -d \
        -v /home/phil/Docker/Ruoyu.Webapi.8001:/app/Data \
        ruoyu.webapi.8001
