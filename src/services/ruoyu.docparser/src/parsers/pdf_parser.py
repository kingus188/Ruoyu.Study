"""PDF parser using MinerU (magic-pdf) for layout analysis, OCR, and formula recognition."""

from __future__ import annotations

import logging
import os
import shutil
import tempfile
import uuid
from pathlib import Path

from src.models.schemas import BoundingBox, InternalImageRef, InternalPageResult
from src.parsers.base import BaseParser

logger = logging.getLogger(__name__)


class PdfParser(BaseParser):
    """Parse PDF documents into Markdown + images using MinerU."""

    async def parse(
        self,
        file_path: str,
        enable_ocr: bool = True,
        enable_llm: bool = False,
    ) -> list[InternalPageResult]:
        """Parse a PDF file using MinerU pipeline.

        The MinerU (magic-pdf) library handles:
        - Layout analysis (DocLayout-YOLO)
        - OCR (PaddleOCR)
        - Image cropping
        - Formula recognition (UniMERNet → LaTeX)
        - Table recognition (TableMaster → Markdown table)
        - Reading order assembly
        """
        # MinerU is CPU-intensive; run in a thread to avoid blocking the event loop
        import asyncio

        return await asyncio.to_thread(
            self._parse_sync, file_path, enable_ocr, enable_llm
        )

    def _parse_sync(
        self,
        file_path: str,
        enable_ocr: bool,
        enable_llm: bool,
    ) -> list[InternalPageResult]:
        """Synchronous MinerU parsing."""
        try:
            from magic_pdf.data.data_reader_writer import FileBasedDataReader, FileBasedDataWriter
            from magic_pdf.data.dataset import PymuDocDataset
        except ImportError:
            logger.error("magic-pdf (MinerU) is not installed. Install with: pip install magic-pdf[full]")
            raise RuntimeError("MinerU (magic-pdf) is not available") from None

        file_path = Path(file_path)
        if not file_path.exists():
            raise FileNotFoundError(f"PDF file not found: {file_path}")

        # Create a temporary output directory
        output_dir = tempfile.mkdtemp(prefix="docparser_mineru_")
        try:
            # Read PDF bytes
            reader = FileBasedDataReader("")
            pdf_bytes = reader.read(file_path)

            # Create dataset
            ds = PymuDocDataset(pdf_bytes)

            # Choose pipeline based on OCR setting
            if enable_ocr and ds.classify() == "ocr":
                infer_result = ds.apply_ocr()
            else:
                infer_result = ds.apply()

            # Export to Markdown
            image_dir = os.path.join(output_dir, "images")
            os.makedirs(image_dir, exist_ok=True)

            # MinerU exports markdown with images saved to image_dir
            content_list = infer_result.get_content_list(
                FileBasedDataWriter(image_dir),
                os.path.join(output_dir, "output"),
            )

            # MinerU also provides markdown string
            markdown_text = infer_result.get_markdown(
                FileBasedDataWriter(image_dir)
            )

            # Build page results from MinerU output
            results = self._build_page_results(
                markdown_text, image_dir, file_path.stem
            )

            return results

        except Exception:
            logger.exception("MinerU parsing failed for %s", file_path)
            raise
        finally:
            # Clean up temp directory
            shutil.rmtree(output_dir, ignore_errors=True)

    def _build_page_results(
        self,
        markdown_text: str,
        image_dir: str,
        doc_id: str,
    ) -> list[InternalPageResult]:
        """Convert MinerU output to InternalPageResult list.

        MinerU returns a single markdown string for the entire document.
        We split by page markers if present, otherwise treat as single page.
        Images are referenced in markdown as ![](images/xxx.png).
        """
        # Find all image files in the image directory
        image_files: dict[str, str] = {}  # filename -> local_path
        if os.path.isdir(image_dir):
            for fname in os.listdir(image_dir):
                if fname.lower().endswith((".png", ".jpg", ".jpeg")):
                    image_files[fname] = os.path.join(image_dir, fname)

        # Split markdown by page breaks if MinerU provides them
        # MinerU uses horizontal rules or specific markers between pages
        pages = self._split_markdown_by_pages(markdown_text)

        results: list[InternalPageResult] = []
        for page_idx, page_md in enumerate(pages):
            page_number = page_idx + 1
            images: list[InternalImageRef] = []

            # Find image references in this page's markdown
            import re

            img_pattern = re.compile(r"!\[([^\]]*)\]\(([^)]+)\)")
            for match in img_pattern.finditer(page_md):
                alt_text = match.group(1) or "图片"
                img_ref_path = match.group(2)

                # Extract filename from path
                img_filename = os.path.basename(img_ref_path)
                local_path = image_files.get(img_filename, "")

                image_id = f"{doc_id}_p{page_number}_{len(images)}"
                images.append(
                    InternalImageRef(
                        image_id=image_id,
                        local_path=local_path,
                        alt_text=alt_text,
                    )
                )

            results.append(
                InternalPageResult(
                    page_number=page_number,
                    markdown=page_md,
                    images=images,
                )
            )

        # If no pages were extracted, return single empty page
        if not results:
            results.append(
                InternalPageResult(
                    page_number=1,
                    markdown=markdown_text or "",
                    images=[],
                )
            )

        return results

    def _split_markdown_by_pages(self, markdown_text: str) -> list[str]:
        """Split markdown text into per-page segments.

        MinerU may output page separators. Common patterns:
        - <!-- Page X --> comments
        - \f (form feed) characters
        - Blank lines with page markers

        If no separators found, return the entire text as one page.
        """
        import re

        # Try splitting by form feed characters
        if "\f" in markdown_text:
            pages = markdown_text.split("\f")
            return [p.strip() for p in pages if p.strip()]

        # Try splitting by MinerU page comments
        page_split = re.split(r"<!--\s*Page\s+\d+\s*-->", markdown_text)
        if len(page_split) > 1:
            return [p.strip() for p in page_split if p.strip()]

        # No page separators found; treat entire document as single page
        return [markdown_text] if markdown_text.strip() else []
