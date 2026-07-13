"""LibreOffice-based document to PDF converter."""

import asyncio
import logging
import os
import tempfile
from dataclasses import dataclass
from pathlib import Path

logger = logging.getLogger(__name__)


@dataclass
class ConversionResult:
    """Result of a conversion operation."""

    pdf_bytes: bytes
    source_filename: str


class LibreOfficeConverter:
    """Wraps LibreOffice headless subprocess for document to PDF conversion."""

    def __init__(self, libreoffice_path: str, timeout: int, max_concurrency: int):
        """Initialize converter.

        Args:
            libreoffice_path: Path to LibreOffice executable.
            timeout: Conversion timeout in seconds.
            max_concurrency: Maximum concurrent conversions.
        """
        self._libreoffice_path = libreoffice_path
        self._timeout = timeout
        self._semaphore = asyncio.Semaphore(max_concurrency)

    @property
    def is_available(self) -> bool:
        """Check if LibreOffice executable is available."""
        return bool(self._libreoffice_path) and os.path.isfile(self._libreoffice_path)

    def _build_command(self, source_path: str, out_dir: str) -> list[str]:
        """Build LibreOffice headless conversion command.

        Args:
            source_path: Path to source file.
            out_dir: Output directory for converted PDF.

        Returns:
            Command arguments list.
        """
        return [
            self._libreoffice_path,
            "--headless",
            "--convert-to",
            "pdf",
            "--outdir",
            out_dir,
            source_path,
        ]

    def _get_output_pdf_path(self, source_path: str, out_dir: str) -> str:
        """Get expected output PDF path.

        LibreOffice replaces the source extension with .pdf.

        Args:
            source_path: Path to source file.
            out_dir: Output directory.

        Returns:
            Expected output PDF path.
        """
        stem = Path(source_path).stem
        return os.path.join(out_dir, f"{stem}.pdf")

    async def convert_to_pdf(self, file_bytes: bytes, filename: str) -> ConversionResult:
        """Convert a file to PDF using LibreOffice headless.

        Args:
            file_bytes: Source file content bytes.
            filename: Source file name (used to preserve extension).

        Returns:
            ConversionResult with PDF bytes.

        Raises:
            RuntimeError: If LibreOffice is not available.
            TimeoutError: If conversion exceeds timeout.
            RuntimeError: If conversion fails or produces no output.
        """
        if not self.is_available:
            raise RuntimeError("LibreOffice not available")

        async with self._semaphore:
            return await self._do_convert(file_bytes, filename)

    async def _do_convert(self, file_bytes: bytes, filename: str) -> ConversionResult:
        """Perform actual conversion (called inside semaphore)."""
        # Sanitize filename to only keep extension
        _, ext = os.path.splitext(filename)
        if not ext:
            ext = ".docx"  # Default extension if none provided

        work_dir = tempfile.mkdtemp(prefix="docconv_")
        try:
            source_path = os.path.join(work_dir, f"input{ext}")
            with open(source_path, "wb") as f:
                f.write(file_bytes)

            cmd = self._build_command(source_path, work_dir)
            logger.info("Starting LibreOffice conversion: %s", filename)

            process = await asyncio.create_subprocess_exec(
                *cmd,
                stdout=asyncio.subprocess.PIPE,
                stderr=asyncio.subprocess.PIPE,
            )

            try:
                stdout, stderr = await asyncio.wait_for(
                    process.communicate(), timeout=self._timeout
                )
            except asyncio.TimeoutError:
                try:
                    process.kill()
                    await process.wait()
                except Exception:
                    pass
                raise TimeoutError(
                    f"LibreOffice conversion timed out after {self._timeout}s"
                )

            if process.returncode != 0:
                err_msg = stderr.decode("utf-8", errors="replace") if stderr else "unknown"
                raise RuntimeError(f"LibreOffice conversion failed: {err_msg}")

            output_pdf = self._get_output_pdf_path(source_path, work_dir)
            if not os.path.isfile(output_pdf):
                raise RuntimeError(
                    f"LibreOffice produced no output PDF (expected: {output_pdf})"
                )

            with open(output_pdf, "rb") as f:
                pdf_bytes = f.read()

            logger.info(
                "Conversion completed: %s -> PDF (%d bytes)", filename, len(pdf_bytes)
            )

            return ConversionResult(pdf_bytes=pdf_bytes, source_filename=filename)

        finally:
            # Clean up working directory
            try:
                import shutil

                shutil.rmtree(work_dir, ignore_errors=True)
            except Exception:
                pass
