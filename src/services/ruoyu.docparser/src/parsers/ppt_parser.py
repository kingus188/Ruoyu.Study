"""PPT (.pptx) parser using python-pptx for slide text and image extraction."""

from __future__ import annotations

import logging
import os
import tempfile
from pathlib import Path

from src.models.schemas import BoundingBox, InternalImageRef, InternalPageResult
from src.parsers.base import BaseParser

logger = logging.getLogger(__name__)


class PptParser(BaseParser):
    """Parse PowerPoint (.pptx) documents into Markdown + images."""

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
            from pptx import Presentation
        except ImportError:
            raise RuntimeError("python-pptx is not installed. Install with: pip install python-pptx") from None

        file_path = Path(file_path)
        if not file_path.exists():
            raise FileNotFoundError(f"PPT file not found: {file_path}")

        prs = Presentation(str(file_path))
        doc_id = file_path.stem
        image_dir = tempfile.mkdtemp(prefix="docparser_ppt_")

        results: list[InternalPageResult] = []

        try:
            for slide_idx, slide in enumerate(prs.slides):
                page_number = slide_idx + 1
                markdown_parts: list[str] = []
                images: list[InternalImageRef] = []
                img_index = 0

                markdown_parts.append(f"## 幻灯片 {page_number}\n")

                for shape in slide.shapes:
                    # Extract text
                    if shape.has_text_frame:
                        for para in shape.text_frame.paragraphs:
                            text = para.text.strip()
                            if text:
                                # Check if it's a title-like shape
                                if shape.shape_type is not None and hasattr(shape, "name"):
                                    name_lower = shape.name.lower()
                                    if "title" in name_lower:
                                        markdown_parts.append(f"### {text}\n")
                                    else:
                                        markdown_parts.append(f"{text}\n")
                                else:
                                    markdown_parts.append(f"{text}\n")

                    # Extract images
                    if shape.shape_type == 13:  # MSO_SHAPE_TYPE.PICTURE
                        image = shape.image
                        image_bytes = image.blob
                        content_type = image.content_type
                        ext = self._content_type_to_ext(content_type)

                        image_id = f"{doc_id}_p{page_number}_{img_index}"
                        filename = f"{image_id}{ext}"
                        local_path = os.path.join(image_dir, filename)

                        with open(local_path, "wb") as f:
                            f.write(image_bytes)

                        images.append(
                            InternalImageRef(
                                image_id=image_id,
                                local_path=local_path,
                                alt_text="图片",
                            )
                        )
                        markdown_parts.append(f"\n![图片]({local_path})\n")
                        img_index += 1

                markdown_text = "\n".join(markdown_parts)
                results.append(
                    InternalPageResult(
                        page_number=page_number,
                        markdown=markdown_text,
                        images=images,
                    )
                )

            return results

        except Exception:
            logger.exception("PPT parsing failed for %s", file_path)
            raise

    def _content_type_to_ext(self, content_type: str) -> str:
        """Map MIME content type to file extension."""
        mapping = {
            "image/png": ".png",
            "image/jpeg": ".jpg",
            "image/gif": ".gif",
            "image/bmp": ".bmp",
            "image/tiff": ".tiff",
        }
        return mapping.get(content_type, ".png")
