"""Dependency injection for FastAPI application."""

from __future__ import annotations

from functools import lru_cache

from src.app.config import Settings, get_settings
from src.services.parse_service import ParseService


@lru_cache
def _get_settings() -> Settings:
    return get_settings()


def settings_dep() -> Settings:
    return _get_settings()


def parse_service_dep() -> ParseService:
    return ParseService(_get_settings())
