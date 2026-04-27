FROM node:20-alpine AS build

WORKDIR /app

COPY package*.json ./

RUN npm ci

COPY . .

RUN npm run build

FROM nginx:1.30.0-alpine

COPY --from=build /app/dist /usr/share/nginx/html
COPY scripts/1.build/nginx.conf /etc/nginx/nginx.conf

EXPOSE 80
