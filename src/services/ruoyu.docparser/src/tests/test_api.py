"""Tests for FastAPI endpoints."""

from __future__ import annotations

from unittest.mock import AsyncMock, patch

import pytest
from httpx import ASGITransport, AsyncClient

from src.app.main import app


@pytest.fixture
async def client():
    transport = ASGITransport(app=app)
    async with AsyncClient(transport=transport, base_url="http://test") as ac:
        yield ac


@pytest.mark.asyncio
async def test_health_check(client):
    response = await client.get("/health")
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "ok"
    assert "version" in data


@pytest.mark.asyncio
async def test_parse_missing_fields(client):
    response = await client.post("/parse", json={})
    assert response.status_code == 422


@pytest.mark.asyncio
async def test_parse_unsupported_source_type(client):
    response = await client.post(
        "/parse",
        json={"file_path": "test.pdf", "source_type": "excel"},
    )
    assert response.status_code == 422


@pytest.mark.asyncio
async def test_parse_file_not_found(client):
    """When the file doesn't exist in OSS, should return 400."""
    with patch("src.services.parse_service.ParseService.parse_document") as mock_parse:
        mock_parse.side_effect = FileNotFoundError("File not found in OSS: test.pdf")
        response = await client.post(
            "/parse",
            json={"file_path": "test.pdf", "source_type": "pdf"},
        )
        assert response.status_code == 400
