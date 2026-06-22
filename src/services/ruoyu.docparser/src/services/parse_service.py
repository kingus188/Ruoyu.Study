"""Core orchestration service: download file, parse, upload images, assemble response."""

from __future__ import annotations

import logging
import os
import tempfile
from pathlib import Path

import boto3
from botocore.config import Config as BotoConfig

from src.app.config import Settings
from src.models.schemas import (
    ImageRef,
    InternalPageResult,
    PageResult,
    ParseResponse,
    SourceType,
)
from src.parsers.base import BaseParser
from src.parsers.pdf_parser import PdfParser
from src.parsers.ppt_parser import PptParser
from src.parsers.word_parser import WordParser

logger = logging.getLogger(__name__)


class ParseService:
    """Orchestrates document parsing: download → parse → upload images → respond."""

    def __init__(self, settings: Settings) -> None:
        self._settings = settings
        self._parsers: dict[SourceType, BaseParser] = {
            SourceType.PDF: PdfParser(),
            SourceType.WORD: WordParser(),
            SourceType.PPT: PptParser(),
        }
        self._s3_client = self._create_s3_client()

    def _create_s3_client(self):
        """Create a boto3 S3 client for SeaweedFS."""
        return boto3.client(
            "s3",
            endpoint_url=self._settings.s3_endpoint,
            aws_access_key_id=self._settings.s3_access_key,
            aws_secret_access_key=self._settings.s3_secret_key,
            config=BotoConfig(
                signature_version="s3v4",
                s3={"addressing_style": "path"},
            ),
        )

    async def parse_document(
        self,
        file_path: str,
        source_type: SourceType,
        enable_ocr: bool = True,
        enable_llm: bool = False,
    ) -> ParseResponse:
        """Full parse pipeline: download → parse → upload images → build response."""
        parser = self._parsers.get(source_type)
        if parser is None:
            raise ValueError(f"Unsupported source_type: {source_type}")

        # Step 1: Download source file from OSS
        local_file = await self._download_from_oss(file_path)

        try:
            # Step 2: Parse document
            internal_pages = await parser.parse(
                local_file, enable_ocr=enable_ocr, enable_llm=enable_llm
            )

            # Step 3: LLM enhancement (optional)
            llm_enhanced = False
            if enable_llm and self._is_llm_configured():
                try:
                    internal_pages = await self._apply_llm_enhancement(internal_pages)
                    llm_enhanced = True
                except Exception:
                    logger.warning("LLM enhancement failed, falling back to pipeline output", exc_info=True)

            # Step 4: Upload images to OSS and replace paths in markdown
            doc_id = Path(file_path).stem
            pages = await self._upload_images_and_build_response(internal_pages, doc_id)

            return ParseResponse(pages=pages, llm_enhanced=llm_enhanced)

        finally:
            # Clean up downloaded file
            if os.path.exists(local_file):
                os.remove(local_file)

    async def parse_local_file(
        self,
        local_path: str,
        source_type: SourceType,
        doc_id: str,
        enable_ocr: bool = True,
        enable_llm: bool = False,
    ) -> ParseResponse:
        """Parse a local file directly (for /parse/upload endpoint).

        Unlike parse_document, this does not download from OSS.
        Images are uploaded to OSS as usual.
        """
        parser = self._parsers.get(source_type)
        if parser is None:
            raise ValueError(f"Unsupported source_type: {source_type}")

        # Parse document directly from local file
        internal_pages = await parser.parse(
            local_path, enable_ocr=enable_ocr, enable_llm=enable_llm
        )

        # LLM enhancement (optional)
        llm_enhanced = False
        if enable_llm and self._is_llm_configured():
            try:
                internal_pages = await self._apply_llm_enhancement(internal_pages)
                llm_enhanced = True
            except Exception:
                logger.warning("LLM enhancement failed, falling back to pipeline output", exc_info=True)

        # Upload images to OSS and replace paths in markdown
        pages = await self._upload_images_and_build_response(internal_pages, doc_id)

        return ParseResponse(pages=pages, llm_enhanced=llm_enhanced)

    async def _download_from_oss(self, file_path: str) -> str:
        """Download a file from SeaweedFS to a local temp file."""
        import asyncio

        return await asyncio.to_thread(self._download_sync, file_path)

    def _download_sync(self, file_path: str) -> str:
        """Synchronous OSS download."""
        try:
            response = self._s3_client.get_object(
                Bucket=self._settings.s3_bucket, Key=file_path
            )
        except self._s3_client.exceptions.NoSuchKey:
            raise FileNotFoundError(f"File not found in OSS: {file_path}")
        except Exception as e:
            raise RuntimeError(f"Failed to download file from OSS: {e}") from e

        # Determine local file extension
        ext = Path(file_path).suffix or ".bin"
        local_path = tempfile.mktemp(prefix="docparser_dl_", suffix=ext)

        body = response["Body"]
        with open(local_path, "wb") as f:
            chunk = body.read(8192)
            while chunk:
                f.write(chunk)
                chunk = body.read(8192)

        logger.info("Downloaded %s to %s", file_path, local_path)
        return local_path

    async def _upload_images_and_build_response(
        self,
        internal_pages: list[InternalPageResult],
        doc_id: str,
    ) -> list[PageResult]:
        """Upload extracted images to OSS, replace local paths in markdown, build response."""
        import asyncio

        pages: list[PageResult] = []
        for page in internal_pages:
            uploaded_images: list[ImageRef] = []

            for img in page.images:
                if not img.local_path or not os.path.exists(img.local_path):
                    logger.warning("Image local path does not exist: %s", img.local_path)
                    continue

                # Build OSS path
                oss_key = f"parsed_images/{doc_id}/p{page.page_number}_{img.image_id.split('_')[-1]}{Path(img.local_path).suffix}"

                # Upload to OSS
                try:
                    await asyncio.to_thread(
                        self._upload_image_sync, img.local_path, oss_key
                    )
                except Exception:
                    logger.error("Failed to upload image %s to OSS", img.image_id, exc_info=True)
                    raise

                # Replace local path in markdown with OSS path
                oss_full_path = f"{self._settings.s3_endpoint}/{self._settings.s3_bucket}/{oss_key}"

                uploaded_images.append(
                    ImageRef(
                        image_id=img.image_id,
                        oss_path=oss_key,
                        alt_text=img.alt_text,
                        bbox=img.bbox,
                    )
                )

            # Replace image references in markdown
            markdown = page.markdown
            for img in page.images:
                if img.local_path:
                    # Replace local path references with OSS path
                    oss_key = f"parsed_images/{doc_id}/p{page.page_number}_{img.image_id.split('_')[-1]}{Path(img.local_path).suffix}"
                    # Replace both absolute and relative local paths
                    markdown = markdown.replace(img.local_path, oss_key)
                    # Also replace just the filename
                    markdown = markdown.replace(os.path.basename(img.local_path), oss_key)

            pages.append(
                PageResult(
                    page_number=page.page_number,
                    markdown=markdown,
                    images=uploaded_images,
                )
            )

        return pages

    def _upload_image_sync(self, local_path: str, oss_key: str) -> None:
        """Synchronous image upload to OSS."""
        content_type = self._guess_content_type(local_path)
        extra_args = {"ContentType": content_type} if content_type else {}

        self._s3_client.upload_file(
            local_path,
            self._settings.s3_bucket,
            oss_key,
            ExtraArgs=extra_args or None,
        )
        logger.info("Uploaded image %s to %s", local_path, oss_key)

    def _is_llm_configured(self) -> bool:
        """Check if LLM enhancement is properly configured."""
        return bool(self._settings.llm_api_url and self._settings.llm_api_key and self._settings.llm_model)

    async def _apply_llm_enhancement(
        self, pages: list[InternalPageResult]
    ) -> list[InternalPageResult]:
        """Apply LLM post-processing to enhance parsing results."""
        import asyncio

        import httpx

        # Combine all page markdown for LLM processing
        full_markdown = "\n\n".join(p.markdown for p in pages)

        prompt = (
            "以下是一份文档的 Markdown 解析结果，请修正以下问题：\n"
            "1. 跨页表格的合并\n"
            "2. 内联公式格式修正\n"
            "3. 表格格式的优化\n"
            "不要添加原文中不存在的内容。返回修正后的 Markdown。"
        )

        payload = {
            "model": self._settings.llm_model,
            "messages": [
                {"role": "system", "content": prompt},
                {"role": "user", "content": full_markdown},
            ],
            "max_tokens": 8192,
            "temperature": 0.0,
        }

        headers = {
            "Authorization": f"Bearer {self._settings.llm_api_key}",
            "Content-Type": "application/json",
        }

        async with httpx.AsyncClient(timeout=self._settings.llm_max_timeout) as client:
            response = await client.post(
                self._settings.llm_api_url,
                json=payload,
                headers=headers,
            )
            response.raise_for_status()
            result = response.json()

        enhanced_markdown = result["choices"][0]["message"]["content"]

        # Re-split enhanced markdown into pages
        # Simple approach: if page count matches, distribute evenly
        # For now, put all enhanced content in the first page
        if pages:
            pages[0].markdown = enhanced_markdown
            # If there were multiple pages, merge into one
            if len(pages) > 1:
                for p in pages[1:]:
                    p.markdown = ""

        return pages

    @staticmethod
    def _guess_content_type(file_path: str) -> str:
        """Guess MIME type from file extension."""
        ext = Path(file_path).suffix.lower()
        mapping = {
            ".png": "image/png",
            ".jpg": "image/jpeg",
            ".jpeg": "image/jpeg",
            ".gif": "image/gif",
            ".bmp": "image/bmp",
            ".tiff": "image/tiff",
            ".webp": "image/webp",
        }
        return mapping.get(ext, "application/octet-stream")
