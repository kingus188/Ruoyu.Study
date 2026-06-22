"""Tests for ParseService orchestration logic."""

from __future__ import annotations

from unittest.mock import MagicMock, patch

import pytest

from src.models.schemas import (
    InternalImageRef,
    InternalPageResult,
    SourceType,
)
from src.services.parse_service import ParseService

from .conftest import get_test_settings


@pytest.fixture
def service():
    return ParseService(get_test_settings())


def test_guess_content_type():
    assert ParseService._guess_content_type("test.png") == "image/png"
    assert ParseService._guess_content_type("test.jpg") == "image/jpeg"
    assert ParseService._guess_content_type("test.jpeg") == "image/jpeg"
    assert ParseService._guess_content_type("test.unknown") == "application/octet-stream"


def test_is_llm_configured_false(service):
    assert service._is_llm_configured() is False


def test_is_llm_configured_true():
    settings = get_test_settings()
    settings.llm_api_url = "http://llm:8000/v1/chat/completions"
    settings.llm_api_key = "test-key"
    settings.llm_model = "test-model"
    service = ParseService(settings)
    assert service._is_llm_configured() is True


@pytest.mark.asyncio
async def test_parse_document_unsupported_source_type(service):
    with pytest.raises(ValueError, match="Unsupported source_type"):
        await service.parse_document("test.xlsx", SourceType.PDF, True, False)
