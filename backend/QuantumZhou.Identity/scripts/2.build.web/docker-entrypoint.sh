#!/bin/sh
set -e

API_PORT="${API_PORT:-5010}"

envsubst '${API_PORT}' < /etc/nginx/nginx.conf.template > /etc/nginx/nginx.conf

exec "$@"
