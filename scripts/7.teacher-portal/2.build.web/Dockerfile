FROM node:20-alpine AS frontend-build
WORKDIR /app
ENV npm_config_registry=https://mirrors.huaweicloud.com/repository/npm/
COPY teacher_portal/frontend/package*json ./
RUN npm ci --registry=https://mirrors.huaweicloud.com/repository/npm/
COPY teacher_portal/frontend/ ./
RUN npm run build

FROM nginx:1.30.0-alpine AS final
COPY --from=frontend-build /app/dist /usr/share/nginx/html
COPY scripts/7.teacher-portal/2.build.web/nginx.conf /etc/nginx/nginx.conf

EXPOSE 80
