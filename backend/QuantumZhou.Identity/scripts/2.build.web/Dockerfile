FROM node:20-alpine AS build

WORKDIR /app

COPY admin_web/package*.json ./

RUN npm ci

COPY admin_web/ ./

RUN npm run build

FROM nginx:1.30.0-alpine

COPY scripts/2.build.web/nginx.conf /etc/nginx/nginx.conf

COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 80
