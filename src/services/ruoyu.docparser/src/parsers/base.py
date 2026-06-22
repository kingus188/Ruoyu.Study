"""Abstract base class for document parsers."""

from __future__ import annotations

from abc import ABC, abstractmethod

from src.models.schemas import InternalPageResult


class BaseParser(ABC):
    """All document parsers must implement this interface."""

    @abstractmethod
    async def parse(
        self,
        file_path: str,
        enable_ocr: bool = True,
        enable_llm: bool = False,
    ) -> list[InternalPageResult]:
        """Parse a document and return per-page Markdown + image references.

        Args:
            file_path: Local file path of the downloaded document.
            enable_ocr: Whether to run OCR on scanned pages.
            enable_llm: Whether to apply LLM post-processing.

        Returns:
            List of InternalPageResult, one per page/slide.
        """
        ...
