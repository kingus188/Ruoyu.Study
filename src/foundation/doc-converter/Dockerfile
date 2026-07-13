# ========== doc-converter Dockerfile ==========
# Stateless document-to-PDF conversion service (FastAPI + LibreOffice)
#
# Independent of Ruoyu.Study build pipeline. Build and run from this directory:
#   docker build -t doc-converter:latest .
#   docker run -d --name doc-converter -p 5050:5050 doc-converter:latest

FROM python:3.11-slim

# Configure apt mirror for Chinese network and install LibreOffice
RUN sed -i 's|deb.debian.org|mirrors.aliyun.com|g' /etc/apt/sources.list.d/debian.sources 2>/dev/null || \
    sed -i 's|deb.debian.org|mirrors.aliyun.com|g' /etc/apt/sources.list 2>/dev/null || true && \
    apt-get update && \
    apt-get install -y --no-install-recommends \
        libreoffice-writer \
        libreoffice-impress \
        libreoffice-calc && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/*

WORKDIR /app

# Install Python dependencies first (better layer caching)
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt -i https://mirrors.huaweicloud.com/repository/pypi/simple

# Copy application code
COPY app/ ./app/

EXPOSE 5050

ENV PORT=5050
ENV MAX_CONCURRENCY=3
ENV CONVERSION_TIMEOUT=60
ENV LOKI_URI=

# Health check (LibreOffice availability is checked via /health endpoint)
HEALTHCHECK --interval=30s --timeout=5s --retries=3 \
    CMD python -c "import urllib.request; urllib.request.urlopen('http://localhost:5050/health', timeout=3)" || exit 1

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "5050"]
