"""Offline checks for manually reviewed exam images (Emenda schemas 43–44, extraction v26–v27).

No database or storage access. Normal uploads use the service's own page receipts.
"""
import hashlib
import json
import re
import uuid


def _require(condition, message):
    if not condition:
        raise ValueError(message)


def _identity(text):
    # Payload.Identity constructs a .NET Guid from the first 16 bytes.
    return uuid.UUID(bytes_le=hashlib.sha256(text.encode()).digest()[:16])


def _digest(value):
    _require(re.fullmatch("[a-f0-9]{64}", value), "Invalid image SHA-256")
    return value


def exam_page(student, exam, sha, mime):
    student = str(uuid.UUID(str(student)))
    exam = uuid.UUID(str(exam)).hex
    suffix = {"image/jpeg": "jpg", "image/png": "png"}[mime]
    page = _identity(f"worksheet:{student}:{_digest(sha)}")
    return page, f"emenda/exam-papers/{_identity(student).hex}/{exam[:2]}/{exam}/{page.hex}.{suffix}"


def picture_target(student, path):
    student = str(uuid.UUID(str(student)))
    return f"emenda/mistake-images/{_identity(student).hex}/{_identity(path).hex}/original.png"


def _coordinate(value):
    _require(type(value) in (int, float) and 0 <= value <= 1, "Invalid region coordinate")
    return int(value) if value in (0, 1) else value


def question_image(job, request, regions, sources, sha):
    """Default vertical composition, one row per region, in reading order."""
    _require(1 <= len(regions) <= 32, "Invalid region count")
    boxes, originals = [], []
    for region in regions:
        source = str(uuid.UUID(str(region["sourceId"])))
        _require(source in sources, "Region points outside the exam")
        x0, y0, x1, y1 = (_coordinate(region[k]) for k in ("x0", "y0", "x1", "y1"))
        _require(x0 < x1 and y0 < y1, "Empty region")
        boxes.append(dict(sourceId=source, x0=x0, y0=y0, x1=x1, y1=y1))
        originals.append(_digest(sources[source]))
    # Match PictureKey and System.Text.Json property order, compact numbers and exponent case.
    payload = dict(kind="question-picture-v1", regions=boxes,
                   rows=[[i] for i in range(len(boxes))], originals=originals)
    wire = json.dumps(payload, separators=(",", ":"))
    wire = re.sub(r"(?<=\d)e-(?=\d+[,}])", "E-", wire)
    key = hashlib.sha256(wire.encode()).hexdigest()
    return f"mistakes/extractions/{job.hex}/versions/{request.hex}/{key}-{_digest(sha)}.png"


def validate_review(student, exam, job, request, pages, sources, questions, items, files, *, archived_pages):
    """Validate the staged records and bytes before any object upload or SQL write.

    items maps item IDs to (source_regions, content, source_detail).
    archived_pages is the ordered (page ID, SHA-256) sequence read before grading.
    files contains (handle, target, digest, bytes) for question pictures only.
    """
    _require(1 <= len(pages) == len(sources) <= 60 and len(set(pages)) == len(pages),
             "Invalid or repeated exam pages")
    _require(len(questions) == len(items) > 0, "Missing review items")
    _require([(str(page), src["sha256"]) for page, src in zip(pages, sources)] ==
             [(str(page), sha) for page, sha in archived_pages], "Archive originals changed")
    expected = {}
    hashes = {}
    for page, source in zip(pages, sources):
        sha = source["sha256"]
        page_id, path = exam_page(student, exam, sha, source["contentType"])
        _require(str(page_id) == str(page) and source["path"] == path, "Invalid exam page reference")
        sid = str(uuid.UUID(str(source["id"])))
        _require(sid not in hashes, "Repeated source ID")
        hashes[sid] = sha

    seen = set()
    for view in questions:
        question, image, item = view["question"], view["primaryImage"], view["itemId"]
        _require(item in items and item not in seen, "Invalid item binding")
        seen.add(item)
        _require(not question.get("composition"), "Custom layouts require Emenda composition")
        path = question_image(job, request, question["regions"], hashes, image["sha256"])
        regions, content, detail = items[item]
        _require(detail["jobId"] == str(job) and detail["questionId"] == question["id"],
                 "Wrong question or job")
        _require(len(regions) == len(content["images"]) == len(detail["retainedFiles"]) == 1,
                 "Expected one composed picture")
        retained = detail["retainedFiles"][0]
        _require(path == image["path"] == regions[0]["sourceImagePath"] ==
                 content["images"][0]["path"] == retained["path"], "Inconsistent picture reference")
        _require(retained["contentType"] == "image/png" and retained["sha256"] == image["sha256"]
                 and retained["length"] == image["length"], "Invalid retained picture metadata")
        expected[path] = (picture_target(student, path), image["sha256"], image["length"])

    for handle, target, sha, data in files:
        _require(expected.pop(handle, None) == (target, sha, len(data)), "Invalid image registration")
        _require(hashlib.sha256(data).hexdigest() == sha, "Image bytes differ from the manifest")
    _require(not expected, "Missing image files")
