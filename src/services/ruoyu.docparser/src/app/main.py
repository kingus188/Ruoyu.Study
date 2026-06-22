"""FastAPI application entry point with routes and lifecycle."""

from __future__ import annotations

import logging

from fastapi import FastAPI, HTTPException

from src.app.config import Settings
from src.app.dependencies import parse_service_dep, settings_dep
from src.models.schemas import (
    HealthResponse,
    ParseRequest,
    ParseResponse,
    SourceType,
)
from src.services.parse_service import ParseService

__version__ = "0.1.0"

logger = logging.getLogger(__name__)


def create_app() -> FastAPI:
    """Application factory."""
    app = FastAPI(
        title="DocParser",
        description="Document parsing microservice: PDF/Word/PPT → Markdown + images",
        version=__version__,
    )

    @app.get("/health", response_model=HealthResponse)
    async def health_check():
        return HealthResponse(status="ok", version=__version__)

    @app.post("/parse", response_model=ParseResponse)
    async def parse_document(
        request: ParseRequest,
        service: ParseService = parse_service_dep,  # type: ignore[assignment]
    ):
        """Parse a document and return Markdown + image references."""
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
