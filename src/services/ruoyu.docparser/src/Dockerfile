# ========== Stage 1: Build Frontend ==========
FROM node:20-alpine AS frontend-build
ARG NPM_REGISTRY=https://mirrors.huaweicloud.com/repository/npm/
ENV npm_config_registry=${NPM_REGISTRY}
ENV npm_config_replace_registry_host=always
WORKDIR /frontend
COPY src/services/ruoyu.docparser/frontend/package*json ./
RUN npm install --registry=${NPM_REGISTRY}
COPY src/services/ruoyu.docparser/frontend/ ./
RUN npm run build

# ========== Stage 2: Build Python ==========
FROM python:3.13-slim AS builder

WORKDIR /build

# System dependencies for MinerU / PaddleOCR
RUN apt-get update && apt-get install -y --no-install-recommends \
    build-essential \
    && rm -rf /var/lib/apt/lists/*

# Copy all source code and install
COPY src/services/ruoyu.docparser/src/ ./
RUN pip install --no-cache-dir --prefix=/install .

# ========== Stage 3: Runtime ==========
FROM python:3.13-slim

WORKDIR /app

# Runtime dependencies for MinerU / PaddleOCR / OpenCV
RUN apt-get update && apt-get install -y --no-install-recommends \
    libgl1-mesa-glx \
    libglib2.0-0 \
    libsm6 \
    libxext6 \
    libxrender1 \
    libgomp1 \
    curl \
    && rm -rf /var/lib/apt/lists/*

# Copy installed packages from builder
COPY --from=builder /install /usr/local

# Copy application code
COPY src/services/ruoyu.docparser/src/ ./

# Copy frontend build output
COPY --from=frontend-build /wwwroot ./wwwroot

# Expose port
EXPOSE 5013

# Health check
HEALTHCHECK --interval=30s --timeout=10s --retries=3 \
    CMD curl -f http://localhost:5013/health || exit 1

# Run
CMD ["uvicorn", "src.app.main:app", "--host", "0.0.0.0", "--port", "5013"]
