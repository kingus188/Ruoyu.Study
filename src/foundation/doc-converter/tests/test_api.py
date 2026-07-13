"""Unit tests for FastAPI API endpoints."""

from unittest.mock import AsyncMock, patch

import pytest
from fastapi.testclient import TestClient

from app.main import app


@pytest.fixture
def initialized_client():
    """Create a test client with initialized converter (LibreOffice unavailable)."""
    # TestClient(app) triggers lifespan, which creates a real converter.
    # On test machines without LibreOffice, is_available will be False,
    # which is what we want for the "unavailable" test scenarios.
    return TestClient(app)


class TestRootEndpoint:
    """Tests for GET / endpoint."""

    def test_root_returns_service_info(self, initialized_client):
        response = initialized_client.get("/")
        assert response.status_code == 200

        data = response.json()
        assert data["service"] == "doc-converter"
        assert data["version"] == "1.0.0"
        assert "/convert" in data["endpoints"]
        assert "/health" in data["endpoints"]


class TestHealthEndpoint:
    """Tests for GET /health endpoint."""

    def test_health_returns_ok(self, initialized_client):
        from app.converter import LibreOfficeConverter

        # Patch is_available to False for deterministic test
        with patch.object(LibreOfficeConverter, "is_available", False):
            response = initialized_client.get("/health")
        assert response.status_code == 200

        data = response.json()
        assert data["status"] == "ok"
        assert data["libreoffice"] == "unavailable"


class TestConvertEndpoint:
    """Tests for POST /convert endpoint."""

    def test_convert_no_file_returns_422(self, initialized_client):
        """Test that missing file returns 422 (FastAPI required field validation)."""
        response = initialized_client.post("/convert")
        assert response.status_code == 422

    def test_convert_empty_filename_returns_400(self, initialized_client):
        """Test that empty filename returns 400."""
        response = initialized_client.post(
            "/convert",
            files={"file": ("", b"some content")},
        )
        assert response.status_code == 400

    def test_convert_empty_file_returns_400(self, initialized_client):
        """Test that empty file content returns 400."""
        response = initialized_client.post(
            "/convert",
            files={"file": ("test.docx", b"")},
        )
        assert response.status_code == 400

    def test_convert_libreoffice_unavailable_returns_500(self, initialized_client):
        """Test that unavailable LibreOffice returns 500."""
        from app.converter import LibreOfficeConverter

        # Explicitly patch is_available to False (don't depend on test machine)
        with patch.object(LibreOfficeConverter, "is_available", False):
            response = initialized_client.post(
                "/convert",
                files={"file": ("test.docx", b"fake docx content")},
            )
        assert response.status_code == 500
        assert response.json()["error"] == "LibreOffice not available"

    def test_convert_successful(self, tmp_path):
        """Test successful conversion returns PDF."""
        from app.converter import LibreOfficeConverter, ConversionResult

        fake_pdf = b"%PDF-1.4 fake pdf bytes"

        async def mock_convert(self, file_bytes, filename):
            return ConversionResult(pdf_bytes=fake_pdf, source_filename=filename)

        # Patch at class level: convert_to_pdf returns fake result,
        # is_available returns True so the endpoint reaches convert_to_pdf.
        with patch.object(LibreOfficeConverter, "convert_to_pdf", mock_convert):
            with patch.object(LibreOfficeConverter, "is_available", True):
                client = TestClient(app)
                response = client.post(
                    "/convert",
                    files={"file": ("test.docx", b"fake docx content")},
                )

        assert response.status_code == 200
        assert response.headers["content-type"] == "application/pdf"
        assert response.content == fake_pdf

    def test_convert_timeout_returns_500(self, tmp_path):
        """Test that conversion timeout returns 500."""
        from app.converter import LibreOfficeConverter

        async def mock_convert_timeout(self, file_bytes, filename):
            raise TimeoutError("timed out")

        # Patch at class level so it applies to the converter instance
        # created by the app lifespan (TestClient triggers lifespan).
        with patch.object(LibreOfficeConverter, "convert_to_pdf", mock_convert_timeout):
            with patch.object(LibreOfficeConverter, "is_available", True):
                client = TestClient(app)
                response = client.post(
                    "/convert",
                    files={"file": ("test.docx", b"fake content")},
                )

        assert response.status_code == 500
        assert response.json()["error"] == "Conversion timed out"

    def test_convert_runtime_error_returns_500(self, tmp_path):
        """Test that RuntimeError returns 500."""
        from app.converter import LibreOfficeConverter

        async def mock_convert_error(self, file_bytes, filename):
            raise RuntimeError("LibreOffice conversion failed: bad file")

        with patch.object(LibreOfficeConverter, "convert_to_pdf", mock_convert_error):
            with patch.object(LibreOfficeConverter, "is_available", True):
                client = TestClient(app)
                response = client.post(
                    "/convert",
                    files={"file": ("test.docx", b"fake content")},
                )

        assert response.status_code == 500
        assert "Conversion failed" in response.json()["error"]
