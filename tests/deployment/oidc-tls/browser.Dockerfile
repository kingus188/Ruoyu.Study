FROM python:3.12-slim
RUN apt-get update && apt-get install -y --no-install-recommends chromium libnss3-tools \
    && rm -rf /var/lib/apt/lists/*
COPY browser_probe.py /opt/browser_probe.py
ENTRYPOINT ["python3", "/opt/browser_probe.py"]
