FROM node:20-alpine AS builder

WORKDIR /app

COPY admin_web/package*.json ./
RUN npm ci

COPY admin_web/ ./
RUN npm run build

FROM nginx:1.30.0-alpine

RUN apk add --no-cache gettext

COPY scripts/2.build.web/nginx.conf.template /etc/nginx/nginx.conf.template
COPY scripts/2.build.web/docker-entrypoint.sh /docker-entrypoint.sh

COPY --from=builder /app/dist /usr/share/nginx/html

RUN chown -R nginx:nginx /usr/share/nginx/html && \
    chmod -R 755 /usr/share/nginx/html && \
    chmod +x /docker-entrypoint.sh

EXPOSE 80

HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:80/ || exit 1

ENTRYPOINT ["/docker-entrypoint.sh"]
CMD ["nginx", "-g", "daemon off;"]
