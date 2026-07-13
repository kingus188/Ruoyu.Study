"""Loki log handler using standard library only (no extra dependencies).

Pushes log records to Loki's HTTP push API (/loki/api/v1/push).
Each log line is labeled with job=doc-converter for Grafana filtering.

If the Loki endpoint is unreachable, warnings are emitted to stderr but do not
block the application. This handler is best-effort.
"""

import json
import logging
import threading
import urllib.request


class LokiHandler(logging.Handler):
    """Async, non-blocking log handler that pushes to Loki HTTP API.

    Uses a background thread to avoid blocking the event loop on network I/O.
    Failures are silently dropped (best-effort logging).
    """

    def __init__(self, loki_uri: str, job: str = "doc-converter"):
        """Initialize handler.

        Args:
            loki_uri: Base URI of Loki (e.g. http://ruoyu-loki:3100).
            job: Label value for the 'job' label.
        """
        super().__init__()
        self._push_url = loki_uri.rstrip("/") + "/loki/api/v1/push"
        self._labels = {"job": job}

    def emit(self, record: logging.LogRecord) -> None:
        """Emit a log record to Loki asynchronously (non-blocking)."""
        try:
            msg = self.format(record)
            # Loki expects nanosecond-precision Unix timestamp as string
            ts_ns = str(int(record.created * 1e9))

            payload = {
                "streams": [
                    {
                        "stream": self._labels,
                        "values": [[ts_ns, msg]],
                    }
                ]
            }

            # Push in a daemon thread to avoid blocking the event loop
            thread = threading.Thread(
                target=self._post,
                args=(payload,),
                daemon=True,
            )
            thread.start()
        except Exception:
            # Best-effort: never raise from a log handler
            pass

    def _post(self, payload: dict) -> None:
        """POST payload to Loki push endpoint."""
        try:
            data = json.dumps(payload).encode("utf-8")
            req = urllib.request.Request(
                self._push_url,
                data=data,
                headers={"Content-Type": "application/json"},
                method="POST",
            )
            with urllib.request.urlopen(req, timeout=5) as resp:
                resp.read()
        except Exception:
            # Best-effort: drop on failure
            pass


def setup_logging(loki_uri: str) -> None:
    """Configure root logger with console handler and optional Loki handler.

    Args:
        loki_uri: Loki base URI. Empty string disables Loki handler.
    """
    root = logging.getLogger()
    root.setLevel(logging.INFO)

    # Console handler
    console = logging.StreamHandler()
    console.setFormatter(
        logging.Formatter("%(asctime)s %(levelname)s %(name)s - %(message)s")
    )
    root.addHandler(console)

    # Loki handler (optional)
    if loki_uri:
        loki = LokiHandler(loki_uri)
        loki.setFormatter(
            logging.Formatter("%(levelname)s %(name)s - %(message)s")
        )
        root.addHandler(loki)
        # Use stderr-level logging here so it goes to console, not to Loki (avoid recursion)
        print(f"Loki logging enabled: {loki_uri}", flush=True)
