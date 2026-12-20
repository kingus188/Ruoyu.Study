FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /app
COPY src/teacher_portal/frontend/package*json ./
RUN npm ci --registry=${NPM_REGISTRY}
COPY src/ruoyu.common/frontend/shared/ ../../ruoyu.common/frontend/shared/
COPY src/teacher_portal/frontend/ ./
RUN npm run build

FROM nginx:1.31.10-alpine3.24@sha256:7fc0fb4af7bf006aeb31aea88069976060f8f0a0a86b667126742cc17f4e31ae AS final
COPY --from=frontend-build /app/dist /usr/share/nginx/html
COPY src/teacher_portal/frontend/nginx.conf /etc/nginx/nginx.conf

EXPOSE 80
