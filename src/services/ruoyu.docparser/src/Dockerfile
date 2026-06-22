# ========== Stage 1: Build ==========
FROM python:3.13-slim AS builder

WORKDIR /build

# System dependencies for MinerU / PaddleOCR
RUN apt-get update && apt-get install -y --no-install-recommends \
    build-essential \
    && rm -rf /var/lib/apt/lists/*

# Copy project definition and install dependencies
COPY src/services/ruoyu.docparser/src/pyproject.toml ./
RUN pip install --no-cache-dir --prefix=/install .

# Copy application code and reinstall with app code
COPY src/services/ruoyu.docparser/src/ ./
RUN pip install --no-cache-dir --prefix=/install .

# ========== Stage 2: Runtime ==========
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

# Expose port
EXPOSE 5013

# Health check
HEALTHCHECK --interval=30s --timeout=10s --retries=3 \
    CMD curl -f http://localhost:5013/health || exit 1

# Run
CMD ["uvicorn", "src.app.main:app", "--host", "0.0.0.0", "--port", "5013"]
