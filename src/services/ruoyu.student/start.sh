#!/bin/bash
set -e

IMAGE_NAME="ruoyu.study.student:20260501"
CONTAINER_NAME="ruoyu-student"
Port="5005"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

DB_NAME="ruoyu_study_student"

# Optional local service identity is supplied only by deployment-owned files.
SERVICE_AUTH_ARGS=()
if [ -n "${STUDENT_SERVICE_AUTH_ENV_FILE:-}" ] || [ -n "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:-}" ]; then
    : "${STUDENT_SERVICE_AUTH_ENV_FILE:?A protected service authentication env file is required}"
    : "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:?Service authentication key material is required}"
    test -f "${STUDENT_SERVICE_AUTH_ENV_FILE}"
    test "$(stat -c '%a' "${STUDENT_SERVICE_AUTH_ENV_FILE}")" = 600
    test "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:0:1}" = /
    case "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR}" in *','*|*$'\n'*|*$'\r'*) exit 2 ;; esac
    test -d "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR}"
    SERVICE_AUTH_ARGS+=(--env-file "${STUDENT_SERVICE_AUTH_ENV_FILE}" --mount "type=bind,source=${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR},target=/run/ruoyu/mistake-public-keys,readonly")
fi

# Lexarbor supplies separate credentials for the catalog and optional notebook integration.
LEXARBOR_ARGS=()
if [ -n "${STUDENT_LEXARBOR_ENV_FILE:-}" ]; then
    if [[ "$STUDENT_LEXARBOR_ENV_FILE" != /* ]] ||
       [ ! -f "$STUDENT_LEXARBOR_ENV_FILE" ] ||
       [ ! -r "$STUDENT_LEXARBOR_ENV_FILE" ] ||
       [ "$(stat -c '%a' "$STUDENT_LEXARBOR_ENV_FILE")" != 600 ]; then
        echo "FAIL: STUDENT_LEXARBOR_ENV_FILE must be an absolute path to a readable mode-0600 file." >&2
        exit 1
    fi
    LEXARBOR_ARGS+=(--env-file "$STUDENT_LEXARBOR_ENV_FILE")
fi

# Optional AI provider for candidate sign-in lines (LoginQuoteAi). By default the same
# OpenAI-compatible provider as Mistake's analysis (VL_*); without a key the console adds lines by hand.
LOGIN_QUOTE_AI_API_KEY="${LOGIN_QUOTE_AI_API_KEY:-${VL_API_KEY:-}}"
LOGIN_QUOTE_AI_ARGS=()
if [ -n "$LOGIN_QUOTE_AI_API_KEY" ]; then
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__ApiKey=${LOGIN_QUOTE_AI_API_KEY}")
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__BaseUrl=${LOGIN_QUOTE_AI_BASE_URL:-${VL_API_BASE_URL:-https://api.stepfun.com/v1}}")
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__Model=${LOGIN_QUOTE_AI_MODEL:-${VL_MODEL:-step-3.7-flash}}")
fi

# Optional vocabulary photo import (ADR-0027): off unless VOCAB_PHOTO_IMPORT_ENABLED=true. It needs StructaDoc's
# address and a scoped key holding only image:recognize, and a model, by default the same VL_* provider.
PHOTO_IMPORT_ARGS=()
if [ "${VOCAB_PHOTO_IMPORT_ENABLED:-false}" = true ]; then
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImport__Enabled=true")
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImport__BaseUrl=${VOCAB_PHOTO_IMPORT_STRUCTADOC_URL:-}")
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImport__ApiKey=${VOCAB_PHOTO_IMPORT_STRUCTADOC_KEY:-}")
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImportAi__ApiKey=${VOCAB_PHOTO_IMPORT_AI_API_KEY:-${VL_API_KEY:-}}")
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImportAi__BaseUrl=${VOCAB_PHOTO_IMPORT_AI_BASE_URL:-${VL_API_BASE_URL:-https://api.stepfun.com/v1}}")
    PHOTO_IMPORT_ARGS+=(-e "VocabularyPhotoImportAi__Model=${VOCAB_PHOTO_IMPORT_AI_MODEL:-${VL_MODEL:-step-3.7-flash}}")
    if [ "${VOCAB_PHOTO_IMPORT_DEBUG_LOGS:-false}" = true ]; then
        PHOTO_IMPORT_ARGS+=(-e "Serilog__MinimumLevel__Override__Ruoyu.Study.Student.Service.VocabularyPhotoAiChecker=Debug")
    fi
fi

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  ${SERVICE_AUTH_ARGS[@]+"${SERVICE_AUTH_ARGS[@]}"} \
  ${LEXARBOR_ARGS[@]+"${LEXARBOR_ARGS[@]}"} \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${Port}:5005" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e Database__Name="${DB_NAME}" \
  ${LOGIN_QUOTE_AI_ARGS[@]+"${LOGIN_QUOTE_AI_ARGS[@]}"} \
  ${PHOTO_IMPORT_ARGS[@]+"${PHOTO_IMPORT_ARGS[@]}"} \
  "$IMAGE_NAME"
