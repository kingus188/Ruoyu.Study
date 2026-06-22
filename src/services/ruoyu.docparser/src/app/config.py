"""Application configuration loaded from environment variables."""

from __future__ import annotations

from pydantic_settings import BaseSettings


class Settings(BaseSettings):
    # Server
    docparser_port: int = 5013
    log_level: str = "INFO"

    # S3 / SeaweedFS
    s3_endpoint: str = "http://localhost:8333"
    s3_access_key: str = ""
    s3_secret_key: str = ""
    s3_bucket: str = "documents"

    # MinerU
    mineru_device: str = "cpu"  # cpu | cuda

    # LLM enhancement (optional)
    llm_api_url: str = ""
    llm_api_key: str = ""
    llm_model: str = ""
    llm_max_timeout: int = 30  # seconds

    model_config = {"env_file": ".env", "env_file_encoding": "utf-8"}


def get_settings() -> Settings:
    return Settings()
