"""Tests for PPT parser."""

from __future__ import annotations

import os
import tempfile

import pytest

from src.parsers.ppt_parser import PptParser


@pytest.fixture
def parser():
    return PptParser()


def _create_test_pptx(path: str):
    """Create a minimal .pptx file for testing."""
    from pptx import Presentation

    prs = Presentation()
    slide_layout = prs.slide_layouts[1]  # Title and Content
    slide = prs.slides.add_slide(slide_layout)
    slide.shapes.title.text = "Test Slide Title"
    slide.placeholders[1].text = "Test slide content"

    # Add a second slide
    slide2 = prs.slides.add_slide(prs.slide_layouts[0])
    slide2.shapes.title.text = "Second Slide"

    prs.save(path)


class TestPptParser:

    @pytest.mark.asyncio
    async def test_parse_text_only(self, parser, tmp_path):
        """Test parsing a PPT with text only."""
        pptx_path = str(tmp_path / "test.pptx")
        _create_test_pptx(pptx_path)

        result = await parser.parse(pptx_path)
        assert len(result) == 2
        assert result[0].page_number == 1
        assert "Test Slide Title" in result[0].markdown
        assert result[1].page_number == 2
        assert "Second Slide" in result[1].markdown

    @pytest.mark.asyncio
    async def test_parse_file_not_found(self, parser):
        """Test that FileNotFoundError is raised for missing files."""
        with pytest.raises(FileNotFoundError):
            await parser.parse("/nonexistent/file.pptx")
