"""Word (.docx) parser using python-docx for paragraph, image, and table extraction."""

from __future__ import annotations

import logging
import os
import tempfile
import uuid
from pathlib import Path

from src.models.schemas import BoundingBox, InternalImageRef, InternalPageResult
from src.parsers.base import BaseParser

logger = logging.getLogger(__name__)


class WordParser(BaseParser):
    """Parse Word (.docx) documents into Markdown + images."""

    async def parse(
        self,
        file_path: str,
        enable_ocr: bool = True,
        enable_llm: bool = False,
    ) -> list[InternalPageResult]:
        import asyncio

        return await asyncio.to_thread(
            self._parse_sync, file_path
        )

    def _parse_sync(self, file_path: str) -> list[InternalPageResult]:
        try:
            from docx import Document
            from docx.opc.constants import RELATIONSHIP_TYPE as RT
        except ImportError:
            raise RuntimeError("python-docx is not installed. Install with: pip install python-docx") from None

        file_path = Path(file_path)
        if not file_path.exists():
            raise FileNotFoundError(f"Word file not found: {file_path}")

        doc = Document(str(file_path))
        doc_id = file_path.stem
        image_dir = tempfile.mkdtemp(prefix="docparser_word_")

        images: list[InternalImageRef] = []
        markdown_parts: list[str] = []

        try:
            img_index = 0

            for element in doc.element.body:
                tag = element.tag.split("}")[-1] if "}" in element.tag else element.tag

                if tag == "p":
                    # Paragraph
                    from docx.text.paragraph import Paragraph

                    para = Paragraph(element, doc)
                    text = para.text.strip()
                    if not text:
                        # Check for inline images in runs
                        for run in para.runs:
                            for drawing in run._element.findall(
                                ".//{http://schemas.openxmlformats.org/wordprocessingml/2006/main}drawing"
                            ):
                                img_ref = self._extract_drawing_image(
                                    drawing, doc, image_dir, doc_id, img_index
                                )
                                if img_ref:
                                    images.append(img_ref)
                                    markdown_parts.append(f"\n![{img_ref.alt_text}]({img_ref.local_path})\n")
                                    img_index += 1
                        continue

                    # Determine heading level
                    style_name = para.style.name if para.style else ""
                    if style_name.startswith("Heading"):
                        try:
                            level = int(style_name.replace("Heading", "").strip())
                            markdown_parts.append(f"{'#' * level} {text}\n")
                        except ValueError:
                            markdown_parts.append(f"{text}\n")
                    else:
                        markdown_parts.append(f"{text}\n")

                elif tag == "tbl":
                    # Table
                    from docx.table import Table

                    table = Table(element, doc)
                    md_table = self._table_to_markdown(table)
                    if md_table:
                        markdown_parts.append(f"\n{md_table}\n")

            # Word documents are treated as a single page
            markdown_text = "\n".join(markdown_parts)

            return [
                InternalPageResult(
                    page_number=1,
                    markdown=markdown_text,
                    images=images,
                )
            ]

        except Exception:
            logger.exception("Word parsing failed for %s", file_path)
            raise

    def _extract_drawing_image(
        self,
        drawing_element,
        doc,
        image_dir: str,
        doc_id: str,
        img_index: int,
    ) -> InternalImageRef | None:
        """Extract an image from a drawing element and save to image_dir."""
        try:
            from docx.opc.constants import RELATIONSHIP_TYPE as RT

            # Find the blip (image reference) in the drawing
            blips = drawing_element.findall(
                ".//{http://schemas.openxmlformats.org/drawingml/2006/main}blip"
            )
            if not blips:
                return None

            embed_attr = blips[0].get(
                "{http://schemas.openxmlformats.org/officeDocument/2006/relationships}embed"
            )
            if not embed_attr:
                return None

            # Get the image part from the relationship
            rel = doc.part.rels.get(embed_attr)
            if not rel or not rel.target_ref:
                return None

            image_part = rel.target_part
            image_bytes = image_part.blob

            # Determine extension
            content_type = image_part.content_type
            ext = self._content_type_to_ext(content_type)

            image_id = f"{doc_id}_p1_{img_index}"
            filename = f"{image_id}{ext}"
            local_path = os.path.join(image_dir, filename)

            with open(local_path, "wb") as f:
                f.write(image_bytes)

            return InternalImageRef(
                image_id=image_id,
                local_path=local_path,
                alt_text="图片",
            )

        except Exception:
            logger.warning("Failed to extract image from Word drawing element", exc_info=True)
            return None

    def _table_to_markdown(self, table) -> str:
        """Convert a Word table to Markdown table format."""
        rows = []
        for row in table.rows:
            cells = [cell.text.strip().replace("\n", " ") for cell in row.cells]
            rows.append("| " + " | ".join(cells) + " |")

        if not rows:
            return ""

        # Add header separator after first row
        col_count = len(table.rows[0].cells)
        separator = "| " + " | ".join(["---"] * col_count) + " |"
        rows.insert(1, separator)

        return "\n".join(rows)

    def _content_type_to_ext(self, content_type: str) -> str:
        """Map MIME content type to file extension."""
        mapping = {
            "image/png": ".png",
            "image/jpeg": ".jpg",
            "image/gif": ".gif",
            "image/bmp": ".bmp",
            "image/tiff": ".tiff",
            "image/x-emf": ".emf",
            "image/x-wmf": ".wmf",
        }
        return mapping.get(content_type, ".png")
