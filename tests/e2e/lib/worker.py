"""Controlled Worker cases: consume existing contracts without browser login."""
from __future__ import annotations

import base64
import hashlib
import http.client
import json
import os
import re
import ssl
import stat
import struct
import time
import uuid
from datetime import datetime, timezone
from pathlib import Path
from urllib import error, parse, request

from .admin_session import _NoRedirect, _origin
from .client import _status_value


class WorkerError(RuntimeError):
    def __init__(self, kind, status=0):
        self.kind, self.status = kind, status
        super().__init__(f"Worker errorKind={kind} status={status}")


def require(condition, kind):
    if not condition:
        raise WorkerError(kind)


def guid(value):
    try:
        result = str(uuid.UUID(value))
        require(result == value and result != str(uuid.UUID(int=0)), "invalid_identity")
        return result
    except (ValueError, TypeError, AttributeError):
        raise WorkerError("invalid_identity") from None


def object_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "duplicate_json_key")
        result[key] = value
    return result


def digest(value):
    require(isinstance(value, str) and re.fullmatch(r"[0-9a-f]{64}", value), "invalid_digest")
    return value


def utc(value):
    try:
        date = datetime.fromisoformat(value.replace("Z", "+00:00"))
        require(date.utcoffset() == timezone.utc.utcoffset(date) and date.year >= 2000, "invalid_receipt_time")
    except (ValueError, TypeError, AttributeError):
        raise WorkerError("invalid_receipt_time") from None


def encode(*values):
    return base64.b64encode(b"".join(struct.pack("<i", len(v.encode())) + v.encode() for v in values)).decode()


def ordinal(value):
    return value.encode("utf-16-be", errors="surrogatepass")


def returned_digest(student, comments, reason, images):
    values = [student, comments or "", reason or ""]
    for image in images:
        values.extend([image["path"], image["type"]])
    canonical = "".join(f"{len(v.encode('utf-16-le', errors='surrogatepass')) // 2}:{v}|" for v in values)
    # .NET's default UTF8 encoder replaces isolated UTF16 surrogates by U+FFFD.
    canonical = canonical.encode("utf-16-le", errors="surrogatepass").decode("utf-16-le", errors="replace")
    return hashlib.sha256(canonical.encode()).hexdigest()


def material(filename):
    try:
        path = Path(filename).absolute()
        resolved = path.resolve(strict=True)
        repo = Path(__file__).resolve().parents[3]
        require(path == resolved and not resolved.is_relative_to(repo), "unsafe_identity_path")
        with os.fdopen(os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK), "r", encoding="utf-8") as stream:
            info = os.fstat(stream.fileno())
            require(stat.S_ISREG(info.st_mode) and not info.st_mode & 0o077 and info.st_size <= 32768, "unsafe_identity_file")
            raw = stream.read(32769)
            require(len(raw.encode("utf-8")) <= 32768, "unsafe_identity_file")
            data = json.loads(raw, object_pairs_hook=object_pairs)
        require(isinstance(data, dict) and set(data) == {"version", "origins", "identity", "tokens"}, "invalid_identity_schema")
        require(type(data["version"]) is int and data["version"] == 1, "invalid_identity_schema")
        origins, identity, tokens = data["origins"], data["identity"], data["tokens"]
        require(isinstance(origins, dict) and set(origins) == {"user", "teacher", "student", "mistake"}, "invalid_identity_schema")
        for origin in origins.values():
            _origin(origin)
        require(isinstance(identity, dict) and set(identity) == {"studentId", "studentAccountId", "teacherAccountId"}, "invalid_identity_schema")
        guid(identity["studentId"])
        require(isinstance(tokens, dict) and set(tokens) == {"user", "teacher", "admin", "snapshot", "handoff", "return"}, "invalid_identity_schema")
        for value in list(tokens.values()) + list(identity.values()):
            require(isinstance(value, str) and 0 < len(value) <= 8192 and all(32 < ord(c) < 127 for c in value), "invalid_identity_value")
        require(identity["studentAccountId"] != identity["teacherAccountId"], "invalid_identity_value")
        return data
    except WorkerError:
        raise
    except Exception:
        raise WorkerError("unreadable_identity") from None


class WorkerClient:
    def __init__(self, filename=None):
        self.filename = filename or os.environ.get("E2E_WORKER_IDENTITY_FILE", "")
        self.initial = material(self.filename)
        self.origins, self.identity = self.initial["origins"], self.initial["identity"]
        self.student = self.identity["studentId"]
        self.created = set()
        self.protected = set()
        self.source = self.revision = None
        self.fixed_manifest = None
        self.fixture_dir = Path(os.environ.get("E2E_FIXTURE_DIR", Path(__file__).resolve().parents[2] / "integration" / "fixtures"))
        try:
            context = ssl.create_default_context()
            if os.environ.get("E2E_CA_BUNDLE_FILE"):
                context.load_verify_locations(cafile=os.environ["E2E_CA_BUNDLE_FILE"])
            self.opener = request.build_opener(request.ProxyHandler({}), _NoRedirect(), request.HTTPSHandler(context=context))
            self.timeout = float(os.environ.get("E2E_HTTP_TIMEOUT", "20"))
            self.poll_timeout = float(os.environ.get("E2E_MISTAKE_TIMEOUT", "180"))
            self.poll_interval = float(os.environ.get("E2E_POLL_INTERVAL", "1"))
            require(self.timeout > 0 and self.poll_timeout > 0 and self.poll_interval >= 0, "invalid_timeout")
        except WorkerError:
            raise
        except Exception:
            raise WorkerError("invalid_tls_or_timeout") from None

    def call(self, role, method, path, payload=None, raw_body=None, content_type=None, missing=False):
        require(role in self.origins and method in {"GET", "POST", "DELETE"}, "invalid_request")
        p = parse.urlsplit(path)
        require(path.startswith("/api/") and not p.netloc and not p.scheme and not p.fragment and not "\\" in path and not "%" in p.path and all(ord(c) > 32 and ord(c) < 127 for c in path) and not any(s in {".", ".."} for s in p.path.split("/")), "invalid_request")
        data = material(self.filename)
        require(data["origins"] == self.origins and data["identity"] == self.identity, "identity_changed")
        token_key = {"user": "user", "teacher": "teacher", "student": "admin", "mistake": "admin"}[role]
        if role == "student" and path.startswith("/api/integrations/mistake/"):
            token_key = "return" if "/returns/" in path else "handoff" if path.endswith("/handoff") else "snapshot"
        headers = {"Accept": "application/json", "Authorization": "Bearer " + data["tokens"][token_key]}
        # Emenda standalone authenticates callers with a per-caller credential (ADR-0031);
        # the Bearer header stays harmless because Emenda does not validate it.
        mistake_api_key = os.environ.get("E2E_MISTAKE_API_KEY", "")
        if role == "mistake" and mistake_api_key:
            headers["X-Emenda-Api-Key"] = mistake_api_key
        if payload is not None:
            require(raw_body is None, "invalid_request")
            raw_body = json.dumps(payload, ensure_ascii=False).encode()
            content_type = "application/json"
        if content_type:
            headers["Content-Type"] = content_type
        req = request.Request(self.origins[role] + path, data=raw_body, headers=headers, method=method)
        try:
            with self.opener.open(req, timeout=self.timeout) as response:
                require(response.status in {200, 201, 202, 204}, "unexpected_status")
                raw = response.read(4 * 1024 * 1024 + 1)
                require(len(raw) <= 4 * 1024 * 1024, "response_too_large")
                if response.status == 204 and method == "DELETE":
                    return None
                value = json.loads(raw, object_pairs_hook=object_pairs)
                require(isinstance(value, (dict, list)), "invalid_response")
                return value
        except error.HTTPError as exc:
            status = exc.code
            exc.close()
            if status == 404 and missing:
                return None
            raise WorkerError("redirect_rejected" if 300 <= status < 400 else "http_error", status) from None
        except WorkerError:
            raise
        except (ValueError, UnicodeError):
            raise WorkerError("invalid_json_response") from None
        except (error.URLError, OSError, TimeoutError, http.client.HTTPException):
            raise WorkerError("network_result_unknown") from None

    @staticmethod
    def data(value):
        require(isinstance(value, dict), "invalid_response")
        require(value.get("success", True) is True, "business_failure")
        result = value.get("data", value)
        require(isinstance(result, (dict, list)), "invalid_response")
        return result

    def get_upload(self, record, missing=False):
        value = self.call("student", "GET", f"/api/students/{self.student}/uploads/{guid(record)}", missing=missing)
        if value is None:
            return None
        data = self.data(value)
        require(data.get("id") == record and data.get("studentId") == self.student, "upload_identity_mismatch")
        return data

    def connect(self):
        user = self.data(self.call("user", "GET", "/api/auth/me"))
        teacher = self.data(self.call("teacher", "GET", "/api/auth/me"))
        require(isinstance(user.get("userInfo"), dict) and user["userInfo"].get("userId") == self.identity["studentAccountId"], "user_identity_mismatch")
        require(isinstance(teacher.get("userInfo"), dict) and teacher["userInfo"].get("userId") == self.identity["teacherAccountId"] and teacher.get("isTeacher") is True and 1 in teacher["userInfo"].get("subjects", []), "teacher_identity_mismatch")
        accounts = self.data(self.call("student", "GET", f"/api/students/{self.student}/accounts"))
        require(isinstance(accounts, dict) and isinstance(accounts.get("accountIds"), list) and all(isinstance(a, str) and a for a in accounts["accountIds"]) and self.identity["studentAccountId"] in accounts["accountIds"], "account_binding_mismatch")
        # Teacher BFF verifies its actual trusted identity and assigned subjects.
        self.data(self.call("teacher", "GET", "/api/mistake/pending-reviews?page=1&pageSize=50&subjects=1"))

    def upload(self, fixtures):
        parts = []
        for name in fixtures:
            try:
                content = (self.fixture_dir / name).read_bytes()
            except OSError:
                raise WorkerError("fixture_unavailable") from None
            boundary = "ruoyu-e2e-" + uuid.uuid4().hex
            body = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="e2e.png"\r\nContent-Type: image/png\r\n\r\n'.encode() + content + f"\r\n--{boundary}--\r\n".encode())
            result = self.call("user", "POST", "/api/image/upload-part", raw_body=body, content_type=f"multipart/form-data; boundary={boundary}")
            require(isinstance(result.get("partId"), str) and result["partId"], "upload_part_missing")
            parts.append(result["partId"])
        result = self.call("user", "POST", "/api/image/upload", {"studentId": self.student, "partIds": parts})
        record = guid(result.get("uploadRecordId"))
        self.created.add(record)
        self.source = record
        return record

    def intake(self):
        value = self.call("mistake", "GET", f"/api/mistakes/intakes/{self.source}/{self.revision}", missing=True)
        if value is None:
            return None
        data = self.data(value)
        manifest = data.get("manifest")
        require(isinstance(manifest, dict) and manifest.get("sourceUploadId") == self.source and manifest.get("contentRevision") == self.revision and manifest.get("studentId") == self.student, "manifest_identity_mismatch")
        guid(manifest.get("snapshotId"))
        utc(manifest.get("acquiredAt"))
        require(isinstance(manifest.get("acquiredBy"), str) and manifest["acquiredBy"], "invalid_manifest")
        require(isinstance(manifest.get("images"), list) and manifest["images"] and isinstance(manifest.get("imageRotations"), list) and all(type(r) is int for r in manifest["imageRotations"]), "invalid_manifest")
        for image in manifest["images"]:
            require(isinstance(image, dict) and set(image) == {"path", "type", "length", "sha256"} and isinstance(image["path"], str) and image["path"] and isinstance(image["type"], str) and type(image["length"]) is int and image["length"] >= 0, "invalid_manifest")
            digest(image["sha256"])
        require(data.get("mode") == "Automatic" and data.get("sourceState") == "SourceRetained", "invalid_intake")
        require(type(data.get("materialized")) is bool and type(data.get("targetReady")) is bool and type(data.get("handoffCompleted")) is bool, "invalid_intake")
        self.protected.add(self.source)
        if self.fixed_manifest is None:
            self.fixed_manifest = manifest
        else:
            require(self.fixed_manifest == manifest, "manifest_changed")
        return data

    def poll(self, check):
        deadline = time.monotonic() + self.poll_timeout
        while True:
            result = check()
            if result is not None:
                return result
            require(time.monotonic() < deadline, "pending_timeout")
            time.sleep(self.poll_interval)

    def wait_ready(self, image_count):
        def check():
            if self.fixed_manifest is None:
                current = self.get_upload(self.source)
                # Classification can legitimately change revision before acquisition.
                self.revision = guid(current.get("contentRevision"))
            intake = self.intake()
            if not intake or not intake["materialized"] or not intake["targetReady"]:
                return None
            require(isinstance(intake.get("itemIds"), list) and len(intake["itemIds"]) == 1, "wrong_item_count")
            images = [i for i in intake["manifest"]["images"] if i["type"] == "mistake"]
            require(len(images) == image_count and len({i["path"] for i in images}) == image_count, "wrong_manifest_images")
            item = self.item(guid(intake["itemIds"][0]), intake)
            require(item.get("reviewStatus") == 1, "unexpected_review_status")
            self.snapshot(intake)
            self.verify_images(intake)
            self.verify_pending_item(item)
            return intake, item
        return self.poll(check)

    def verify_pending_item(self, item):
        # Pending rows summarize sources; actual item identity comes from detail.
        page, deadline = 1, time.monotonic() + self.poll_timeout
        while True:
            value = self.call("teacher", "GET", f"/api/mistake/pending-reviews?page={page}&pageSize=50&subjects=1")
            pending = self.data(value)
            self.page_meta(value, page, 50, "page", "pageSize", "total", "totalPages")
            require(isinstance(pending, list) and all(isinstance(p, dict) for p in pending), "invalid_pending_reviews")
            matches = [p for p in pending if p.get("sourceUploadId") == self.source and p.get("studentId") == self.student and p.get("subject") == item["subject"]]
            if matches:
                require(len(matches) == 1 and matches[0].get("grade") == item["grade"] and type(matches[0].get("pendingCount")) is int and matches[0]["pendingCount"] > 0 and type(matches[0].get("totalCount")) is int and matches[0]["totalCount"] >= matches[0]["pendingCount"], "invalid_pending_reviews")
                break
            require(page < value["totalPages"], "pending_review_missing")
            require(time.monotonic() < deadline, "pending_timeout")
            page += 1
        detail = self.data(self.call("teacher", "GET", f"/api/mistake/review-detail/{self.source}"))
        require(isinstance(detail, dict) and detail.get("sourceUploadId") == self.source and isinstance(detail.get("items"), list) and all(isinstance(i, dict) for i in detail["items"]), "invalid_review_detail")
        selected = [i for i in detail["items"] if i.get("id") == item["id"]]
        require(len(selected) == 1 and all(selected[0].get(k) == item[k] for k in ["studentId", "sourceUploadId", "subject", "grade", "sourceRegions", "reviewStatus"]), "review_item_mismatch")

    @staticmethod
    def page_meta(meta, page, size, page_key="page", size_key="size", total_key="totalCount", pages_key="totalPages"):
        require(isinstance(meta, dict) and all(type(meta.get(k)) is int for k in [page_key, size_key, total_key, pages_key]) and meta[page_key] == page and meta[size_key] == size and meta[total_key] >= 0 and meta[pages_key] == (meta[total_key] + size - 1) // size, "invalid_page_metadata")

    def verify_rejected_history(self, item):
        page, deadline = 1, time.monotonic() + self.poll_timeout
        while True:
            query = parse.urlencode({"studentId": self.student, "subject": item["subject"], "grade": item["grade"], "reviewStatus": 3, "page": page, "size": 100})
            result = self.data(self.call("mistake", "GET", "/api/mistakes?" + query))
            require(isinstance(result, dict) and isinstance(result.get("items"), list) and all(isinstance(i, dict) for i in result["items"]), "invalid_rejected_history")
            self.page_meta(result.get("pageMeta"), page, 100)
            selected = [i for i in result["items"] if i.get("id") == item["id"]]
            if selected:
                require(len(selected) == 1 and selected[0].get("reviewStatus") == 3 and all(selected[0].get(k) == item[k] for k in ["studentId", "sourceUploadId", "subject", "grade", "sourceRegions"]), "return_history_mismatch")
                return
            require(page < result["pageMeta"]["totalPages"], "return_history_missing")
            require(time.monotonic() < deadline, "pending_timeout")
            page += 1

    def item(self, item_id, intake):
        item = self.data(self.call("mistake", "GET", f"/api/mistakes/{guid(item_id)}"))
        require(item.get("id") == item_id and item.get("studentId") == self.student and item.get("sourceUploadId") == self.source, "item_identity_mismatch")
        require(type(item.get("subject")) is int and item["subject"] == 1 and type(item.get("grade")) is int and 1 <= item["grade"] <= 12, "item_scope_mismatch")
        paths = [i["path"] for i in intake["manifest"]["images"] if i["type"] == "mistake"]
        regions = item.get("sourceRegions")
        require(isinstance(regions, list) and [r.get("sourceImagePath") for r in regions] == paths and all(r.get("boundingBox") is None for r in regions), "original_regions_changed")
        return item

    def download(self, role, path, expected):
        api = "/api/mistakes/presigned-url" if role == "mistake" else "/api/oss/presigned-url"
        signed = self.data(self.call(role, "POST", api, {"objectPath": path, "size": "full"}))
        url = signed.get("url")
        try:
            parsed = parse.urlsplit(url)
            require(isinstance(url, str) and parsed.hostname and not parsed.username and not parsed.password and not parsed.fragment and all(ord(c) > 32 and ord(c) < 127 for c in url), "invalid_signed_url")
            origin = f"{parsed.scheme}://{parsed.netloc}"
            _origin(origin)
            # Signed object requests deliberately have no Authorization or Cookie.
            with self.opener.open(request.Request(url, method="GET"), timeout=self.timeout) as response:
                require(response.status == 200, "object_unavailable")
                raw = response.read(expected["length"] + 1)
            require(len(raw) == expected["length"] and hashlib.sha256(raw).hexdigest() == expected["sha256"], "object_bytes_mismatch")
        except WorkerError:
            raise
        except Exception:
            raise WorkerError("object_unavailable") from None

    def verify_images(self, intake):
        images = {i["path"]: i for i in intake["manifest"]["images"] if i["type"] == "mistake"}
        targets = intake.get("targets")
        require(isinstance(targets, list) and len(targets) == len(images) and {t.get("sourcePath") for t in targets} == set(images), "incomplete_targets")
        for target in targets:
            require(target.get("state") == "Verified" and isinstance(target.get("targetKey"), str), "target_not_verified")
            prefix = f"mistakes/source-targets/{self.source}/{self.revision}/"
            key = target["targetKey"]
            require(key.startswith(prefix) and key.endswith("/original"), "target_identity_mismatch")
            guid(key[len(prefix):-len("/original")])
            self.download("mistake", target["sourcePath"], images[target["sourcePath"]])
            self.download("mistake", key, images[target["sourcePath"]])

    def review(self, item, rejected):
        payload = {"id": item["id"], "reviewStatus": 3 if rejected else 2}
        if rejected:
            payload["returnReason"] = "E2E rejection"
        result = self.call("teacher", "POST", "/api/mistake/review-item", payload)
        require(result.get("success") is True or (rejected and result.get("success") is False and (result.get("errorKind") == "return_pending" or result.get("message") == "退回处理中，请稍后重试")), "review_failed")

    def snapshot(self, intake):
        value = self.call("student", "GET", f"/api/integrations/mistake/uploads/{self.source}/snapshots/{self.revision}")
        require(value == intake["manifest"], "snapshot_changed")

    def wait_approved(self, initial, item):
        def check():
            intake = self.intake()
            require(intake is not None, "intake_disappeared")
            handoff = intake.get("handoff")
            if handoff is None:
                require(intake["handoffCompleted"] is False, "bad_handoff")
                return None
            op = "mistake-handoff:" + initial["manifest"]["snapshotId"]
            require(handoff.get("operationId") == op and handoff.get("state") in {"Prepared", "Sending", "Completed"} and handoff.get("sealed") is True, "bad_handoff")
            if handoff["state"] != "Completed":
                require(intake["handoffCompleted"] is False, "bad_handoff")
                return None
            require(intake["handoffCompleted"] is True, "bad_handoff")
            receipt = self.data(self.call("student", "GET", f"/api/integrations/mistake/uploads/{self.source}/snapshots/{self.revision}/handoff"))
            require(receipt.get("operationId") == op and receipt.get("sourceUploadId") == self.source and receipt.get("contentRevision") == self.revision and receipt.get("snapshotId") == initial["manifest"]["snapshotId"] and receipt.get("studentId") == self.student and receipt.get("receiptId") == handoff.get("receiptId"), "handoff_receipt_mismatch")
            guid(receipt.get("receiptId")); utc(receipt.get("committedAt")); utc(handoff.get("completedAt"))
            groups = digest(receipt.get("groupsDigest"))
            manifest = {i["path"]: i for i in initial["manifest"]["images"]}
            targets = encode(*(encode(t["sourcePath"], t["targetKey"], str(manifest[t["sourcePath"]]["length"]), manifest[t["sourcePath"]]["sha256"]) for t in sorted(intake["targets"], key=lambda t: ordinal(t["sourcePath"]))))
            canonical = encode("source-handoff-v1", op, self.source, self.revision, initial["manifest"]["snapshotId"], self.student, groups, targets)
            require(receipt.get("digestVersion") == "source-handoff-v1" and receipt.get("payloadDigest") == hashlib.sha256(canonical.encode()).hexdigest(), "handoff_digest_mismatch")
            remaining = [i for i in initial["manifest"]["images"] if i["type"] != "mistake"]
            require(type(receipt.get("recordDeleted")) is bool and receipt["recordDeleted"] == (not remaining) and type(receipt.get("remainingImageCount")) is int and receipt["remainingImageCount"] == len(remaining), "handoff_projection_mismatch")
            current = self.get_upload(self.source, missing=True)
            if receipt["recordDeleted"]:
                require(current is None and receipt.get("resultingContentRevision") is None, "handoff_projection_mismatch")
            else:
                guid(receipt.get("resultingContentRevision"))
                if current is not None:
                    guid(current.get("contentRevision"))
                    if current["contentRevision"] == receipt["resultingContentRevision"]:
                        require(current.get("imageEntries") == [{"path": i["path"], "type": i["type"]} for i in remaining] and current.get("imageRotations") == initial["manifest"]["imageRotations"], "handoff_projection_mismatch")
                # Later legitimate editing/consumption cannot invalidate the
                # original committed receipt or cause a second handoff.
            require(self.item(item["id"], intake).get("reviewStatus") == 2, "review_not_confirmed")
            self.snapshot(intake); self.verify_images(intake)
            return receipt
        return self.poll(check)

    def wait_returned(self, initial, item):
        op = "mistake-return:" + item["id"]
        captured = None
        def check():
            nonlocal captured
            intake = self.intake()
            require(intake is not None, "intake_disappeared")
            returns = intake.get("returns")
            require(isinstance(returns, list), "invalid_returns")
            matched = [r for r in returns if r.get("itemId") == item["id"]]
            if not matched:
                require(not returns, "return_identity_mismatch")
                return None
            require(len(matched) == 1 and matched[0].get("operationId") == op, "return_identity_mismatch")
            returned = matched[0]
            require(returned.get("state") in {"Prepared", "Sending", "Completed"}, "return_conflict")
            if returned["state"] != "Completed":
                return None
            record = guid(returned.get("confirmedRecordId")); utc(returned.get("completedAt"))
            self.protected.add(record)
            receipt = self.data(self.call("student", "GET", f"/api/integrations/mistake/returns/{op}/receipt"))
            require(receipt.get("operationId") == op and receipt.get("studentId") == self.student and receipt.get("uploadRecordId") == record and receipt.get("digestVersion") == "returned-payload-v1", "return_receipt_mismatch")
            utc(receipt.get("createdAt"))
            current = self.get_upload(record, missing=True)
            if captured is None:
                require(current is not None, "return_payload_not_observed")
                images = current.get("imageEntries")
                originals = [i for i in initial["manifest"]["images"] if i["type"] == "mistake"]
                require(_status_value(current.get("status")) == 5 and current.get("comments") == "Rejected" and current.get("returnReason") == "E2E rejection" and isinstance(images, list) and len(images) == len(originals), "return_payload_mismatch")
                for image, original in zip(images, originals):
                    require(isinstance(image, dict) and set(image) == {"path", "type"} and image["type"] == "mistake", "return_payload_mismatch")
                    prefix = f"uploads/mistake-returns/{item['id']}/"
                    require(isinstance(image["path"], str) and image["path"].startswith(prefix) and image["path"].endswith("/original.jpg"), "return_payload_mismatch")
                    guid(image["path"][len(prefix):-len("/original.jpg")])
                    self.download("student", image["path"], original)
                captured = images
            require(receipt.get("payloadDigest") == returned_digest(self.student, "Rejected", "E2E rejection", captured), "return_digest_mismatch")
            require(self.item(item["id"], intake).get("reviewStatus") == 3, "return_not_rejected")
            self.verify_rejected_history(item)
            self.snapshot(intake); self.verify_images(intake)
            return receipt
        return self.poll(check)

    def cleanup(self):
        # A racing worker can acquire a just-created record between any GET and
        # DELETE. The existing read APIs cannot establish deletability atomically.
        # Leave these exact owned IDs for the caller; never reset protected data.
        for record in sorted(self.created | self.protected):
            print(f"RETAINED: Worker record {record}")


def run_case(client, fixtures, rejected=False):
    client.connect()
    client.upload(fixtures)
    intake, item = client.wait_ready(len(fixtures))
    client.review(item, rejected)
    if rejected:
        client.wait_returned(intake, item)
    else:
        client.wait_approved(intake, item)
