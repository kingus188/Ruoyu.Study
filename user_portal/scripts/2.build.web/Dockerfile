FROM node:20-alpine AS frontend-build
WORKDIR /app
COPY user_portal/frontend/package*json ./
RUN npm ci
COPY user_portal/frontend/ ./
RUN npm run build

FROM nginx:1.30.0-alpine AS final
COPY --from=frontend-build /app/dist /usr/share/nginx/html
COPY user_portal/scripts/2.build.web/nginx.conf /etc/nginx/conf.d/default.conf

EXPOSE 80
