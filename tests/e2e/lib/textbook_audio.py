"""Inputs and safe result records for the real textbook-audio deployment case."""
import hashlib
import json
import os
from pathlib import Path
import re
import stat
from urllib.parse import urlsplit
import uuid


class InputError(ValueError):
    """A fixed classification; never includes private input values."""


def _pairs(items):
    result = {}
    for key, value in items:
        if key in result:
            raise InputError("duplicate_key")
        result[key] = value
    return result


def _shape(value, keys):
    if not isinstance(value, dict) or set(value) != set(keys):
        raise InputError("invalid_shape")


def _string(value, limit=256):
    if not isinstance(value, str) or not 1 <= len(value) <= limit or any(ord(c) < 32 or ord(c) == 127 for c in value):
        raise InputError("invalid_string")
    return value


def _file(value, *, private=False, maximum=32768):
    path = Path(_string(value, 4096))
    if not path.is_absolute() or path.is_symlink() or path.resolve() != path:
        raise InputError("unsafe_file")
    try:
        info = path.stat()
    except OSError:
        raise InputError("unreadable_file") from None
    if not stat.S_ISREG(info.st_mode) or not 0 < info.st_size <= maximum:
        raise InputError("unsafe_file")
    if private and (info.st_mode & 0o077 or info.st_uid != os.getuid()):
        raise InputError("private_file_permissions")
    return path


def _uuid(value, code):
    try:
        if not isinstance(value, str) or str(uuid.UUID(value)) != value or uuid.UUID(value).int == 0:
            raise ValueError()
    except (ValueError, TypeError, AttributeError):
        raise InputError(code) from None
    return value


def load_fixture(filename):
    """Read an operator-owned fixture. It cannot enable TLS bypass or mock APIs."""
    path = _file(filename, private=True)
    try:
        value = json.loads(path.read_text(), object_pairs_hook=_pairs)
    except (OSError, UnicodeError, json.JSONDecodeError):
        raise InputError("invalid_json") from None
    _shape(value, {"version", "owner", "origins", "admin", "learner", "studentIds", "documentFileId", "parseId",
                   "mp3File", "mp3Sha256", "components"})
    # Version 1 described the removed Lexarbor upload contract (ADR-0021).
    if type(value["version"]) is not int or value["version"] != 2:
        raise InputError("unsupported_version")
    if not re.fullmatch(r"[a-z][a-z0-9-]{7,62}", _string(value["owner"])):
        raise InputError("invalid_owner")
    _shape(value["origins"], {"identity", "doctheca", "user"})
    for origin in value["origins"].values():
        try:
            parsed = urlsplit(_string(origin, 2048))
            port = parsed.port
        except ValueError:
            raise InputError("invalid_origin") from None
        if (parsed.scheme != "https" or not parsed.hostname or parsed.username or parsed.password
                or parsed.path or parsed.query or parsed.fragment or port == 0):
            raise InputError("invalid_origin")
    if len(set(value["origins"].values())) != 3:
        raise InputError("origins_must_differ")
    for name in ("admin", "learner"):
        _shape(value[name], {"username", "password"})
        for item in value[name].values():
            _string(item, 1024)
    ids = value["studentIds"]
    if not isinstance(ids, list) or len(ids) != 2 or any(not isinstance(item, str) for item in ids) or len(set(ids)) != 2:
        raise InputError("two_students_required")
    for student in ids:
        _uuid(student, "invalid_student")
    _uuid(value["documentFileId"], "invalid_document")
    _uuid(value["parseId"], "invalid_parse")
    _shape(value["components"], {"study", "signacore", "doctheca"})
    for component in value["components"].values():
        _shape(component, {"commit", "image"})
        if not re.fullmatch(r"[0-9a-f]{40}", _string(component["commit"])):
            raise InputError("invalid_commit")
        if not re.fullmatch(r"(?:[a-z0-9./:_-]+@)?sha256:[0-9a-f]{64}", _string(component["image"])):
            raise InputError("immutable_image_required")
    media = _file(value["mp3File"], maximum=134217728)
    if not re.fullmatch(r"[0-9a-f]{64}", _string(value["mp3Sha256"])) or hashlib.sha256(media.read_bytes()).hexdigest() != value["mp3Sha256"]:
        raise InputError("media_digest_mismatch")
    return value


def safe_result(fixture, cases, *, browser, physical_devices=None):
    """Only explicit observed cases can pass; absent deployment/device coverage stays absent."""
    if not isinstance(cases, dict) or not cases or any(type(v) is not bool for v in cases.values()):
        raise InputError("invalid_results")
    if any(not re.fullmatch(r"[a-z][a-z0-9_]{1,100}", key) for key in cases):
        raise InputError("invalid_case_name")
    return {"scope": "owned_real_deployment", "components": fixture["components"],
            "browser": _string(browser), "physicalDevices": physical_devices or [],
            "cases": cases, "passed": all(cases.values()),
            "sharedEnvironmentDeployment": False, "globalInternetReachability": "not_tested"}
