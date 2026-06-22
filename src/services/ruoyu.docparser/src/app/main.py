"""FastAPI application entry point with routes and lifecycle."""

from __future__ import annotations

import logging
import os
import tempfile
from pathlib import Path

from fastapi import FastAPI, HTTPException, UploadFile, File, Form
from fastapi.staticfiles import StaticFiles

from src.app.config import Settings
from src.app.dependencies import parse_service_dep
from src.models.schemas import (
    HealthResponse,
    ParseRequest,
    ParseResponse,
    SourceType,
)
from src.services.parse_service import ParseService

__version__ = "0.1.0"

logger = logging.getLogger(__name__)

# Extension to SourceType mapping
_EXT_TO_SOURCE: dict[str, SourceType] = {
    ".pdf": SourceType.PDF,
    ".docx": SourceType.WORD,
    ".pptx": SourceType.PPT,
}


def create_app() -> FastAPI:
    """Application factory."""
    app = FastAPI(
        title="DocParser",
        description="Document parsing microservice: PDF/Word/PPT → Markdown + images",
        version=__version__,
    )

    # ---------- API routes ----------

    @app.get("/health", response_model=HealthResponse)
    async def health_check():
        return HealthResponse(status="ok", version=__version__)

    @app.post("/parse", response_model=ParseResponse)
    async def parse_document(
        request: ParseRequest,
        service: ParseService = parse_service_dep,  # type: ignore[assignment]
    ):
        """Parse a document by OSS path and return Markdown + image references."""
        logger.info(
            "Parse request: file_path=%s, source_type=%s, enable_ocr=%s, enable_llm=%s",
            request.file_path,
            request.source_type.value,
            request.enable_ocr,
            request.enable_llm,
        )

        try:
            result = await service.parse_document(
                file_path=request.file_path,
                source_type=request.source_type,
                enable_ocr=request.enable_ocr,
                enable_llm=request.enable_llm,
            )
        except FileNotFoundError as e:
            logger.warning("File not found: %s", e)
            raise HTTPException(status_code=400, detail=str(e)) from e
        except ValueError as e:
            logger.warning("Invalid request: %s", e)
            raise HTTPException(status_code=422, detail=str(e)) from e
        except RuntimeError as e:
            logger.error("Parse engine error: %s", e)
            raise HTTPException(status_code=500, detail=f"Parse engine error: {e}") from e
        except Exception as e:
            logger.exception("Unexpected error during parsing")
            raise HTTPException(status_code=500, detail=f"Internal error: {e}") from e

        logger.info(
            "Parse complete: %d pages, llm_enhanced=%s",
            len(result.pages),
            result.llm_enhanced,
        )
        return result

    @app.post("/parse/upload", response_model=ParseResponse)
    async def parse_uploaded_file(
        file: UploadFile = File(...),
        enable_ocr: bool = Form(True),
        enable_llm: bool = Form(False),
        service: ParseService = parse_service_dep,  # type: ignore[assignment]
    ):
        """Upload a file and parse it. Source type is inferred from extension."""
        if not file.filename:
            raise HTTPException(status_code=422, detail="Filename is required")

        ext = Path(file.filename).suffix.lower()
        source_type = _EXT_TO_SOURCE.get(ext)
        if source_type is None:
            supported = ", ".join(_EXT_TO_SOURCE.keys())
            raise HTTPException(
                status_code=422,
                detail=f"Unsupported file extension: {ext}. Supported: {supported}",
            )

        logger.info(
            "Upload parse request: filename=%s, source_type=%s, enable_ocr=%s, enable_llm=%s",
            file.filename,
            source_type.value,
            enable_ocr,
            enable_llm,
        )

        # Save uploaded file to a temp location
        suffix = ext
        tmp_path = tempfile.mktemp(prefix="docparser_upload_", suffix=suffix)
        try:
            contents = await file.read()
            with open(tmp_path, "wb") as f:
                f.write(contents)

            # Parse using local file path
            try:
                result = await service.parse_local_file(
                    local_path=tmp_path,
                    source_type=source_type,
                    doc_id=Path(file.filename).stem,
                    enable_ocr=enable_ocr,
                    enable_llm=enable_llm,
                )
            except RuntimeError as e:
                logger.error("Parse engine error: %s", e)
                raise HTTPException(status_code=500, detail=f"Parse engine error: {e}") from e
            except Exception as e:
                logger.exception("Unexpected error during parsing uploaded file")
                raise HTTPException(status_code=500, detail=f"Internal error: {e}") from e

            logger.info(
                "Upload parse complete: %d pages, llm_enhanced=%s",
                len(result.pages),
                result.llm_enhanced,
            )
            return result
        finally:
            if os.path.exists(tmp_path):
                os.remove(tmp_path)

    # ---------- Static files (Web UI) ----------
    wwwroot = Path(__file__).resolve().parent.parent.parent / "wwwroot"
    if wwwroot.is_dir():
        app.mount("/", StaticFiles(directory=str(wwwroot), html=True), name="static")

    return app


app = create_app()


def main():
    """Run the application with uvicorn."""
    import uvicorn

    settings = Settings()
    logging.basicConfig(level=getattr(logging, settings.log_level.upper(), logging.INFO))

    uvicorn.run(
        "src.app.main:app",
        host="0.0.0.0",
        port=settings.docparser_port,
        log_level=settings.log_level.lower(),
    )


if __name__ == "__main__":
    main()
