"""Unit tests for LokiHandler and setup_logging."""

import json
import logging
from unittest.mock import MagicMock, patch

import pytest

from app.loki_handler import LokiHandler, setup_logging


class TestLokiHandler:
    """Tests for LokiHandler class."""

    def test_init_builds_push_url(self):
        handler = LokiHandler("http://ruoyu-loki:3100")
        assert handler._push_url == "http://ruoyu-loki:3100/loki/api/v1/push"

    def test_init_strips_trailing_slash(self):
        handler = LokiHandler("http://ruoyu-loki:3100/")
        assert handler._push_url == "http://ruoyu-loki:3100/loki/api/v1/push"

    def test_init_sets_default_job_label(self):
        handler = LokiHandler("http://ruoyu-loki:3100")
        assert handler._labels == {"job": "doc-converter"}

    def test_init_accepts_custom_job_label(self):
        handler = LokiHandler("http://ruoyu-loki:3100", job="custom-job")
        assert handler._labels == {"job": "custom-job"}

    def test_emit_starts_thread(self):
        """Test that emit starts a daemon thread to post to Loki."""
        handler = LokiHandler("http://ruoyu-loki:3100")
        handler.setFormatter(logging.Formatter("%(message)s"))

        record = logging.LogRecord(
            name="test",
            level=logging.INFO,
            pathname="",
            lineno=0,
            msg="test message",
            args=None,
            exc_info=None,
        )

        with patch("app.loki_handler.threading.Thread") as mock_thread:
            mock_thread.return_value = MagicMock()
            handler.emit(record)
            mock_thread.assert_called_once()
            # Verify daemon=True
            _, kwargs = mock_thread.call_args
            assert kwargs.get("daemon") is True

    def test_emit_does_not_raise_on_format_error(self):
        """Test that emit swallows exceptions (best-effort logging)."""
        handler = LokiHandler("http://ruoyu-loki:3100")

        # Create a record that will cause format to fail
        record = logging.LogRecord(
            name="test",
            level=logging.INFO,
            pathname="",
            lineno=0,
            msg="test %s %s",  # Missing args for format
            args=None,
            exc_info=None,
        )

        # Should not raise
        with patch("app.loki_handler.threading.Thread", side_effect=Exception("fail")):
            handler.emit(record)

    def test_post_sends_correct_payload(self):
        """Test that _post sends JSON payload to correct URL."""
        import urllib.request

        handler = LokiHandler("http://ruoyu-loki:3100")

        captured_request = []

        def mock_urlopen(req, timeout=None):
            captured_request.append(req)
            response = MagicMock()
            response.__enter__ = MagicMock(return_value=response)
            response.__exit__ = MagicMock(return_value=False)
            response.read = MagicMock(return_value=b"")
            return response

        payload = {
            "streams": [
                {
                    "stream": {"job": "doc-converter"},
                    "values": [["1234567890000000000", "test message"]],
                }
            ]
        }

        with patch("app.loki_handler.urllib.request.urlopen", side_effect=mock_urlopen):
            handler._post(payload)

        assert len(captured_request) == 1
        req = captured_request[0]
        assert req.full_url == "http://ruoyu-loki:3100/loki/api/v1/push"
        assert req.get_method() == "POST"
        assert req.headers.get("Content-type") == "application/json"

        body = json.loads(req.data.decode("utf-8"))
        assert body["streams"][0]["stream"]["job"] == "doc-converter"
        assert body["streams"][0]["values"][0][1] == "test message"

    def test_post_does_not_raise_on_network_error(self):
        """Test that _post swallows network errors (best-effort)."""
        handler = LokiHandler("http://ruoyu-loki:3100")

        with patch(
            "app.loki_handler.urllib.request.urlopen",
            side_effect=ConnectionError("refused"),
        ):
            # Should not raise
            handler._post({"streams": []})


class TestSetupLogging:
    """Tests for setup_logging function."""

    def test_setup_logging_without_loki_only_console(self):
        """Test that empty loki_uri configures only console handler."""
        root = logging.getLogger()
        # Clear existing handlers
        original_handlers = root.handlers[:]
        root.handlers.clear()

        try:
            setup_logging("")
            assert len(root.handlers) == 1
            assert isinstance(root.handlers[0], logging.StreamHandler)
            assert not isinstance(root.handlers[0], LokiHandler)
        finally:
            root.handlers = original_handlers

    def test_setup_logging_with_loki_adds_loki_handler(self):
        """Test that non-empty loki_uri adds LokiHandler."""
        root = logging.getLogger()
        original_handlers = root.handlers[:]
        root.handlers.clear()

        try:
            setup_logging("http://ruoyu-loki:3100")
            assert len(root.handlers) == 2
            assert any(isinstance(h, LokiHandler) for h in root.handlers)
            assert any(
                isinstance(h, logging.StreamHandler) and not isinstance(h, LokiHandler)
                for h in root.handlers
            )
        finally:
            root.handlers = original_handlers

    def test_setup_logging_sets_info_level(self):
        """Test that root logger level is set to INFO."""
        root = logging.getLogger()
        original_level = root.level
        original_handlers = root.handlers[:]
        root.handlers.clear()

        try:
            setup_logging("")
            assert root.level == logging.INFO
        finally:
            root.level = original_level
            root.handlers = original_handlers
