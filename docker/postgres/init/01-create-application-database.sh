#!/bin/sh
set -eu

: "${LOGISTICA_DB_NAME:?LOGISTICA_DB_NAME is required}"
: "${LOGISTICA_DB_USER:?LOGISTICA_DB_USER is required}"
: "${LOGISTICA_DB_PASSWORD:?LOGISTICA_DB_PASSWORD is required}"

psql \
    --set=ON_ERROR_STOP=1 \
    --username "$POSTGRES_USER" \
    --dbname "$POSTGRES_DB" \
    --set=app_db="$LOGISTICA_DB_NAME" \
    --set=app_user="$LOGISTICA_DB_USER" \
    --set=app_password="$LOGISTICA_DB_PASSWORD" \
    --file=/docker-entrypoint-initdb.d/02-create-application-database.sql.template

psql \
    --set=ON_ERROR_STOP=1 \
    --username "$POSTGRES_USER" \
    --dbname "$LOGISTICA_DB_NAME" \
    --command='CREATE EXTENSION IF NOT EXISTS vector;'
