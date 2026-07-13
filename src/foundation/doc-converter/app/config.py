"""Configuration for doc-converter service."""

import os
from dataclasses import dataclass


@dataclass(frozen=True)
class Settings:
    """Service settings loaded from environment variables."""

    port: int
    max_concurrency: int
    conversion_timeout: int
    libreoffice_path: str
    loki_uri: str

    @classmethod
    def from_env(cls) -> "Settings":
        """Load settings from environment variables with defaults."""
        return cls(
            port=int(os.environ.get("PORT", "5050")),
            max_concurrency=int(os.environ.get("MAX_CONCURRENCY", "3")),
            conversion_timeout=int(os.environ.get("CONVERSION_TIMEOUT", "60")),
            libreoffice_path=os.environ.get("LIBREOFFICE_PATH", ""),
            loki_uri=os.environ.get("LOKI_URI", ""),
        )


def detect_libreoffice_path() -> str:
    """Detect LibreOffice executable path by checking common locations.

    Returns:
        Path to LibreOffice executable, or empty string if not found.
    """
    import shutil

    # Check explicit override first
    override = os.environ.get("LIBREOFFICE_PATH", "")
    if override:
        return override

    # Check common names on PATH
    for name in ("libreoffice", "soffice"):
        path = shutil.which(name)
        if path:
            return path

    # Check common absolute paths
    for candidate in (
        "/usr/bin/libreoffice",
        "/usr/bin/soffice",
        "/usr/local/bin/libreoffice",
        "/usr/local/bin/soffice",
    ):
        if os.path.isfile(candidate) and os.access(candidate, os.X_OK):
            return candidate

    return ""
