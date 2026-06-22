"""Tests for Word parser."""

from __future__ import annotations

import os
import tempfile

import pytest

from src.parsers.word_parser import WordParser


@pytest.fixture
def parser():
    return WordParser()


def _create_test_docx(path: str):
    """Create a minimal .docx file for testing."""
    from docx import Document

    doc = Document()
    doc.add_heading("Test Heading", level=1)
    doc.add_paragraph("Hello, this is a test paragraph.")
    doc.add_paragraph("Second paragraph with more text.")
    doc.save(path)


class TestWordParser:

    @pytest.mark.asyncio
    async def test_parse_text_only(self, parser, tmp_path):
        """Test parsing a Word document with text only."""
        docx_path = str(tmp_path / "test.docx")
        _create_test_docx(docx_path)

        result = await parser.parse(docx_path)
        assert len(result) == 1
        assert result[0].page_number == 1
        assert "Test Heading" in result[0].markdown
        assert "test paragraph" in result[0].markdown

    @pytest.mark.asyncio
    async def test_parse_file_not_found(self, parser):
        """Test that FileNotFoundError is raised for missing files."""
        with pytest.raises(FileNotFoundError):
            await parser.parse("/nonexistent/file.docx")

    def test_table_to_markdown(self, parser):
        """Test Markdown table conversion."""
        from docx import Document

        doc = Document()
        table = doc.add_table(rows=2, cols=2)
        table.cell(0, 0).text = "Header 1"
        table.cell(0, 1).text = "Header 2"
        table.cell(1, 0).text = "Cell 1"
        table.cell(1, 1).text = "Cell 2"

        result = parser._table_to_markdown(table)
        assert "Header 1" in result
        assert "Header 2" in result
        assert "---" in result
