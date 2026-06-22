"""Pydantic request/response models for DocParser API."""

from __future__ import annotations

from enum import Enum

from pydantic import BaseModel, Field


# ---------- Enums ----------

class SourceType(str, Enum):
    PDF = "pdf"
    WORD = "word"
    PPT = "ppt"


# ---------- Request ----------

class ParseRequest(BaseModel):
    file_path: str = Field(..., description="OSS path of the source document")
    source_type: SourceType = Field(..., description="Document type: pdf / word / ppt")
    enable_ocr: bool = Field(True, description="Enable OCR for scanned documents")
    enable_llm: bool = Field(False, description="Enable LLM post-processing enhancement")


# ---------- Response ----------

class BoundingBox(BaseModel):
    x0: float
    y0: float
    x1: float
    y1: float


class ImageRef(BaseModel):
    image_id: str = Field(..., description="Unique image identifier")
    oss_path: str = Field(..., description="Full OSS path of the image")
    alt_text: str = Field("图片", description="Image description for Markdown alt attribute")
    bbox: BoundingBox | None = Field(None, description="Bounding box in original page (pt)")


class PageResult(BaseModel):
    page_number: int = Field(..., description="Page number (1-based)")
    markdown: str = Field(..., description="Markdown content of the page")
    images: list[ImageRef] = Field(default_factory=list, description="Extracted images")


class ParseResponse(BaseModel):
    pages: list[PageResult] = Field(..., description="Parsed pages in order")
    llm_enhanced: bool = Field(False, description="Whether LLM enhancement was actually applied")


# ---------- Health ----------

class HealthResponse(BaseModel):
    status: str
    version: str


# ---------- Internal models (not exposed via API) ----------

class InternalImageRef(BaseModel):
    """Image reference with local file path, used internally before OSS upload."""
    image_id: str
    local_path: str
    alt_text: str = "图片"
    bbox: BoundingBox | None = None
    oss_path: str = ""  # filled after OSS upload


class InternalPageResult(BaseModel):
    """Page result with local image paths, used internally before OSS upload."""
    page_number: int
    markdown: str
    images: list[InternalImageRef] = Field(default_factory=list)
