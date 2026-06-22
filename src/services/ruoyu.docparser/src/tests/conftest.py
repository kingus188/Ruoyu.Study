"""Shared test fixtures for DocParser tests."""

from __future__ import annotations

import os
from pathlib import Path
from unittest.mock import MagicMock

import pytest

from src.app.config import Settings
from src.services.parse_service import ParseService

TESTS_DIR = Path(__file__).parent
DATA_DIR = TESTS_DIR / "data"


def get_test_settings() -> Settings:
    """Return Settings with safe defaults for testing."""
    return Settings(
        docparser_port=5013,
        s3_endpoint="http://localhost:8333",
        s3_access_key="test",
        s3_secret_key="test",
        s3_bucket="documents",
        mineru_device="cpu",
        log_level="DEBUG",
    )


@pytest.fixture
def settings():
    return get_test_settings()


@pytest.fixture
def parse_service(settings):
    return ParseService(settings)
