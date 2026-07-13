"""Unit tests for LibreOfficeConverter."""

import asyncio
import os
import tempfile
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

from app.converter import ConversionResult, LibreOfficeConverter


@pytest.fixture
def converter_with_fake_path(tmp_path):
    """Create a converter with a fake LibreOffice path that exists."""
    fake_lo = tmp_path / "libreoffice"
    fake_lo.write_text("#!/bin/bash\nexit 0\n")
    fake_lo.chmod(0o755)

    return LibreOfficeConverter(
        libreoffice_path=str(fake_lo),
        timeout=30,
        max_concurrency=2,
    )


@pytest.fixture
def converter_no_path():
    """Create a converter with no LibreOffice path."""
    return LibreOfficeConverter(
        libreoffice_path="",
        timeout=30,
        max_concurrency=2,
    )


class TestIsAvailable:
    """Tests for is_available property."""

    def test_available_when_path_exists(self, converter_with_fake_path):
        assert converter_with_fake_path.is_available is True

    def test_unavailable_when_path_empty(self, converter_no_path):
        assert converter_no_path.is_available is False

    def test_unavailable_when_path_not_exists(self, tmp_path):
        converter = LibreOfficeConverter(
            libreoffice_path=str(tmp_path / "nonexistent"),
            timeout=30,
            max_concurrency=1,
        )
        assert converter.is_available is False


class TestBuildCommand:
    """Tests for _build_command method."""

    def test_command_contains_required_args(self, converter_with_fake_path):
        cmd = converter_with_fake_path._build_command("/tmp/input.docx", "/tmp/out")

        assert "--headless" in cmd
        assert "--convert-to" in cmd
        assert "pdf" in cmd
        assert "--outdir" in cmd
        assert "/tmp/input.docx" in cmd
        assert "/tmp/out" in cmd

    def test_command_starts_with_libreoffice_path(self, converter_with_fake_path):
        cmd = converter_with_fake_path._build_command("/tmp/input.docx", "/tmp/out")
        assert cmd[0] == converter_with_fake_path._libreoffice_path


class TestGetOutputPdfPath:
    """Tests for _get_output_pdf_path method."""

    def test_docx_to_pdf(self, converter_with_fake_path):
        result = converter_with_fake_path._get_output_pdf_path(
            "/tmp/input.docx", "/tmp/out"
        )
        assert result == os.path.join("/tmp/out", "input.pdf")

    def test_pptx_to_pdf(self, converter_with_fake_path):
        result = converter_with_fake_path._get_output_pdf_path(
            "/tmp/slides.pptx", "/tmp/out"
        )
        assert result == os.path.join("/tmp/out", "slides.pdf")

    def test_path_with_spaces(self, converter_with_fake_path):
        result = converter_with_fake_path._get_output_pdf_path(
            "/tmp/my document.docx", "/tmp/out"
        )
        assert result == os.path.join("/tmp/out", "my document.pdf")


class TestConvertToPdf:
    """Tests for convert_to_pdf method."""

    @pytest.mark.asyncio
    async def test_raises_when_not_available(self, converter_no_path):
        with pytest.raises(RuntimeError, match="LibreOffice not available"):
            await converter_no_path.convert_to_pdf(b"fake", "test.docx")

    @pytest.mark.asyncio
    async def test_successful_conversion(self, converter_with_fake_path, tmp_path):
        """Test successful conversion by mocking subprocess."""
        fake_pdf_content = b"%PDF-1.4 fake pdf content"

        async def mock_create_subprocess_exec(*args, **kwargs):
            # Simulate LibreOffice writing a PDF file
            # Find the output dir from the command args
            outdir_idx = args.index("--outdir") + 1
            out_dir = args[outdir_idx]
            source_path = args[-1]

            # Get the expected output path
            stem = os.path.splitext(os.path.basename(source_path))[0]
            output_path = os.path.join(out_dir, f"{stem}.pdf")

            with open(output_path, "wb") as f:
                f.write(fake_pdf_content)

            process = AsyncMock()
            process.returncode = 0
            process.communicate = AsyncMock(return_value=(b"", b""))
            return process

        with patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            result = await converter_with_fake_path.convert_to_pdf(
                b"fake docx content", "test.docx"
            )

        assert isinstance(result, ConversionResult)
        assert result.pdf_bytes == fake_pdf_content
        assert result.source_filename == "test.docx"

    @pytest.mark.asyncio
    async def test_conversion_timeout(self, converter_with_fake_path):
        """Test that conversion timeout raises TimeoutError."""
        # Set a very short timeout
        converter_with_fake_path._timeout = 0

        async def mock_create_subprocess_exec(*args, **kwargs):
            process = AsyncMock()
            process.returncode = 0

            async def slow_communicate():
                await asyncio.sleep(10)
                return b"", b""

            process.communicate = slow_communicate
            process.kill = AsyncMock()
            process.wait = AsyncMock()
            return process

        with patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            with pytest.raises(TimeoutError, match="timed out"):
                await converter_with_fake_path.convert_to_pdf(
                    b"fake content", "test.docx"
                )

    @pytest.mark.asyncio
    async def test_conversion_failure_nonzero_returncode(
        self, converter_with_fake_path
    ):
        """Test that non-zero returncode raises RuntimeError."""
        async def mock_create_subprocess_exec(*args, **kwargs):
            process = AsyncMock()
            process.returncode = 1
            process.communicate = AsyncMock(return_value=(b"", b"some error"))
            return process

        with patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            with pytest.raises(RuntimeError, match="LibreOffice conversion failed"):
                await converter_with_fake_path.convert_to_pdf(
                    b"fake content", "test.docx"
                )

    @pytest.mark.asyncio
    async def test_conversion_failure_no_output_pdf(
        self, converter_with_fake_path
    ):
        """Test that missing output PDF raises RuntimeError."""
        async def mock_create_subprocess_exec(*args, **kwargs):
            process = AsyncMock()
            process.returncode = 0
            process.communicate = AsyncMock(return_value=(b"", b""))
            return process

        with patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            with pytest.raises(RuntimeError, match="produced no output PDF"):
                await converter_with_fake_path.convert_to_pdf(
                    b"fake content", "test.docx"
                )

    @pytest.mark.asyncio
    async def test_temp_dir_cleaned_up_after_success(
        self, converter_with_fake_path
    ):
        """Test that temp directory is cleaned up after successful conversion."""
        created_dirs = []

        original_mkdtemp = tempfile.mkdtemp

        def tracking_mkdtemp(*args, **kwargs):
            d = original_mkdtemp(*args, **kwargs)
            created_dirs.append(d)
            return d

        fake_pdf_content = b"%PDF-1.4 fake"

        async def mock_create_subprocess_exec(*args, **kwargs):
            outdir_idx = args.index("--outdir") + 1
            out_dir = args[outdir_idx]
            source_path = args[-1]
            stem = os.path.splitext(os.path.basename(source_path))[0]
            output_path = os.path.join(out_dir, f"{stem}.pdf")
            with open(output_path, "wb") as f:
                f.write(fake_pdf_content)

            process = AsyncMock()
            process.returncode = 0
            process.communicate = AsyncMock(return_value=(b"", b""))
            return process

        with patch(
            "app.converter.tempfile.mkdtemp", side_effect=tracking_mkdtemp
        ), patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            await converter_with_fake_path.convert_to_pdf(b"fake", "test.docx")

        # Verify temp dir was cleaned up
        assert len(created_dirs) == 1
        assert not os.path.exists(created_dirs[0])

    @pytest.mark.asyncio
    async def test_temp_dir_cleaned_up_after_failure(
        self, converter_with_fake_path
    ):
        """Test that temp directory is cleaned up even after failure."""
        created_dirs = []
        original_mkdtemp = tempfile.mkdtemp

        def tracking_mkdtemp(*args, **kwargs):
            d = original_mkdtemp(*args, **kwargs)
            created_dirs.append(d)
            return d

        async def mock_create_subprocess_exec(*args, **kwargs):
            process = AsyncMock()
            process.returncode = 1
            process.communicate = AsyncMock(return_value=(b"", b"error"))
            return process

        with patch(
            "app.converter.tempfile.mkdtemp", side_effect=tracking_mkdtemp
        ), patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=mock_create_subprocess_exec,
        ):
            with pytest.raises(RuntimeError):
                await converter_with_fake_path.convert_to_pdf(b"fake", "test.docx")

        assert len(created_dirs) == 1
        assert not os.path.exists(created_dirs[0])


class TestSemaphore:
    """Tests for concurrency limiting via semaphore."""

    @pytest.mark.asyncio
    async def test_concurrency_limit(self, converter_with_fake_path):
        """Test that semaphore limits concurrent conversions."""
        converter_with_fake_path._semaphore = asyncio.Semaphore(1)

        call_count = 0
        max_concurrent = 0

        async def mock_create_subprocess_exec(*args, **kwargs):
            nonlocal call_count, max_concurrent
            call_count += 1
            max_concurrent = max(max_concurrent, call_count)

            await asyncio.sleep(0.1)

            call_count -= 1

            process = AsyncMock()
            process.returncode = 0
            process.communicate = AsyncMock(return_value=(b"", b""))
            return process

        # Also need to write PDF file for success path
        async def patched_subprocess(*args, **kwargs):
            outdir_idx = args.index("--outdir") + 1
            out_dir = args[outdir_idx]
            source_path = args[-1]
            stem = os.path.splitext(os.path.basename(source_path))[0]
            output_path = os.path.join(out_dir, f"{stem}.pdf")
            with open(output_path, "wb") as f:
                f.write(b"%PDF-1.4 fake")
            return await mock_create_subprocess_exec(*args, **kwargs)

        with patch(
            "app.converter.asyncio.create_subprocess_exec",
            side_effect=patched_subprocess,
        ):
            # Run 3 concurrent conversions with semaphore=1
            tasks = [
                converter_with_fake_path.convert_to_pdf(b"fake", f"test{i}.docx")
                for i in range(3)
            ]
            await asyncio.gather(*tasks)

        # With semaphore=1, max concurrent should be 1
        assert max_concurrent == 1
