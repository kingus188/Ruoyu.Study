"""FastAPI application for doc-converter service."""

import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, File, UploadFile
from fastapi.responses import JSONResponse, Response

from .config import Settings, detect_libreoffice_path
from .converter import LibreOfficeConverter
from .loki_handler import setup_logging

# Setup logging (console + optional Loki) — LOKI_URI read from env
import os

setup_logging(os.environ.get("LOKI_URI", ""))

logger = logging.getLogger(__name__)

# Global converter instance (initialized in lifespan)
_converter: LibreOfficeConverter | None = None
_settings: Settings | None = None


@asynccontextmanager
async def lifespan(app: FastAPI):
    """Application lifespan: initialize converter on startup."""
    global _converter, _settings

    _settings = Settings.from_env()
    lo_path = _settings.libreoffice_path or detect_libreoffice_path()

    _converter = LibreOfficeConverter(
        libreoffice_path=lo_path,
        timeout=_settings.conversion_timeout,
        max_concurrency=_settings.max_concurrency,
    )

    if _converter.is_available:
        logger.info("LibreOffice available at: %s", lo_path)
    else:
        logger.warning("LibreOffice not found, /convert endpoint will return 500")

    logger.info(
        "doc-converter starting on port %s, max_concurrency=%d, timeout=%ds",
        _settings.port,
        _settings.max_concurrency,
        _settings.conversion_timeout,
    )

    yield

    logger.info("doc-converter shutting down")


app = FastAPI(
    title="doc-converter",
    description="Stateless document-to-PDF conversion service (LibreOffice headless)",
    version="1.0.0",
    lifespan=lifespan,
)


@app.get("/")
async def root():
    """Service information."""
    return {
        "service": "doc-converter",
        "version": "1.0.0",
        "endpoints": ["/convert", "/health"],
    }


@app.get("/health")
async def health():
    """Health check endpoint."""
    available = _converter.is_available if _converter else False
    return {"status": "ok", "libreoffice": "available" if available else "unavailable"}


@app.post("/convert")
async def convert(file: UploadFile = File(...)):
    """Convert uploaded Office document to PDF.

    Accepts multipart/form-data with a 'file' field.
    Returns PDF binary stream on success.
    """
    if _converter is None:
        return JSONResponse(
            status_code=500,
            content={"error": "Service not initialized"},
        )

    if not file.filename:
        return JSONResponse(
            status_code=400,
            content={"error": "No file provided"},
        )

    file_bytes = await file.read()
    if not file_bytes:
        return JSONResponse(
            status_code=400,
            content={"error": "Empty file"},
        )

    if not _converter.is_available:
        return JSONResponse(
            status_code=500,
            content={"error": "LibreOffice not available"},
        )

    try:
        result = await _converter.convert_to_pdf(file_bytes, file.filename)
    except TimeoutError as e:
        logger.warning("Conversion timed out: %s", e)
        return JSONResponse(
            status_code=500,
            content={"error": "Conversion timed out"},
        )
    except RuntimeError as e:
        logger.error("Conversion failed: %s", e)
        return JSONResponse(
            status_code=500,
            content={"error": f"Conversion failed: {e}"},
        )
    except Exception as e:
        logger.exception("Unexpected error during conversion")
        return JSONResponse(
            status_code=500,
            content={"error": f"Internal error: {e}"},
        )

    return Response(
        content=result.pdf_bytes,
        media_type="application/pdf",
        headers={
            "Content-Disposition": 'attachment; filename="converted.pdf"',
        },
    )


if __name__ == "__main__":
    import uvicorn

    port = _settings.port if _settings else 5050
    uvicorn.run("app.main:app", host="0.0.0.0", port=port, log_level="info")
