"""Tests for PDF parser (unit tests without MinerU model dependency)."""

from __future__ import annotations

import pytest

from src.parsers.pdf_parser import PdfParser


@pytest.fixture
def parser():
    return PdfParser()


class TestPdfParser:

    def test_split_markdown_by_pages_form_feed(self, parser):
        """Test page splitting by form feed character."""
        md = "Page 1 content\fPage 2 content\fPage 3 content"
        pages = parser._split_markdown_by_pages(md)
        assert len(pages) == 3
        assert "Page 1" in pages[0]
        assert "Page 2" in pages[1]
        assert "Page 3" in pages[2]

    def test_split_markdown_by_pages_comments(self, parser):
        """Test page splitting by HTML comments."""
        md = "Page 1<!-- Page 1 -->Page 2<!-- Page 2 -->Page 3"
        pages = parser._split_markdown_by_pages(md)
        assert len(pages) == 3

    def test_split_markdown_no_separators(self, parser):
        """Test that text without separators returns as single page."""
        md = "Just a single page of text"
        pages = parser._split_markdown_by_pages(md)
        assert len(pages) == 1

    def test_split_markdown_empty(self, parser):
        """Test that empty text returns empty list."""
        pages = parser._split_markdown_by_pages("")
        assert len(pages) == 0

    @pytest.mark.asyncio
    async def test_parse_file_not_found(self, parser):
        """Test that FileNotFoundError is raised for missing files."""
        with pytest.raises(FileNotFoundError):
            await parser.parse("/nonexistent/file.pdf")
