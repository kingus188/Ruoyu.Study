import importlib.util
import io
import json
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from uuid import UUID

from PIL import Image

entry = Path(__file__).parent / "cases/06-worksheet-review.py"
spec = importlib.util.spec_from_file_location("worksheet_review", entry)
case = importlib.util.module_from_spec(spec)
spec.loader.exec_module(case)


class WorksheetReviewTests(unittest.TestCase):
    def setUp(self):
        def guid(n):
            return str(UUID(int=n))

        self.student, self.job_id = guid(1), guid(2)
        self.sources = [guid(3), guid(4)]
        regions = [dict(sourceId=s, x0=0, x1=1, y0=y, y1=1) for s, y in zip(self.sources, (0.5, 0.0))]
        questions = []
        for n, outcome in {"11": "incorrect", "12": "correct", "13": "incorrect", "14": "unknown"}.items():
            if outcome == "correct":
                continue
            questions.append({
                "question": {"id": guid(int(n)), "outcome": outcome, "regions": regions if n == "13" else []},
                "itemId": guid(100 + int(n)), "itemDeleted": False,
                "images": [{"sourceId": s} for s in self.sources] if n == "13" else []
            })
        self.job = dict(id=self.job_id, studentId=self.student, version=1, status="Succeeded",
                        sources=[{"id": s} for s in self.sources], questions=questions, summary={"total": 4})
        self.pages = [(case.FIXTURE / f"worksheet-page-{i}.png").read_bytes() for i in (1, 2)]
        self.confirmed = False
        self.upload_students = []
        self.can_review = True
        self.reviews = 0
        self.logins = []
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        config = Path(folder.name).resolve() / "accounts.json"
        config.write_text(json.dumps({"student": {"studentId": self.student}, "accounts": {"student": {}, "teacher": {}}}))
        config.chmod(0o600)
        self.enterContext(patch.dict(os.environ, E2E_WORKSHEET_ACCOUNTS_FILE=str(config),
                                     E2E_USER_URL="student", E2E_TEACHER_URL="teacher"))
        self.enterContext(patch.object(case, "_file", return_value=config))
        self.enterContext(patch.object(case, "login", side_effect=self.login))
        self.enterContext(patch.object(case, "request", side_effect=self.request))

    def login(self, role, _):
        self.logins.append(role)
        return role, {"students": [{"id": self.student}]}

    def request(self, role, base, path, method="GET", **kwargs):
        self.assertEqual(role, base)
        if path.endswith("/options"):
            return {"data": {"canUpload": role == "student", "canReview": role == "student" and self.can_review}}
        if path.endswith("/extractions") and method == "POST":
            self.assertEqual(role, "student")
            self.assertEqual(kwargs["data"]["studentId"], self.student)
            self.assertEqual([chunk[1][1] for chunk in kwargs["files"]], self.pages)
            self.upload_students.append(kwargs["data"]["studentId"])
            return {"data": {"id": self.job_id}}
        self.assertEqual(kwargs["params"], {"studentId": self.student})
        if path.endswith(self.job_id):
            return {"data": self.job}
        if "/sources/" in path:
            return self.pages[self.sources.index(path.split("/")[-1])]
        if "/images/" in path:
            self.assertEqual(role, "student")
            i = int(path.split("/")[-1])
            with Image.open(io.BytesIO(self.pages[i])) as source:
                crop = source.crop((0, 0 if i else source.height // 2, source.width, source.height))
                data = io.BytesIO()
                crop.save(data, format="PNG")
                return data.getvalue()
        if path.endswith("/mistake"):
            is_control = UUID(path.split("/")[-2]).int == 11
            return {"data": {"reviewStatus": 2 if self.confirmed and not is_control else 1, "rootCause": "stored cause"}}
        if path.endswith("/review"):
            self.assertEqual((role, method, kwargs["json"]["expectedVersion"]), ("student", "POST", 1))
            self.confirmed = True
            self.reviews += 1
            return {"data": {}}
        self.fail("Unexpected fixture request " + path)

    def test_resume_after_review_denial_then_replay(self):
        self.can_review = False
        with self.assertRaisesRegex(ValueError, "审核权限"):
            case.run()
        self.assertEqual(self.reviews, 0)
        self.can_review = True
        case.run()
        case.run()
        self.assertEqual(len(set(self.upload_students)), 1)
        self.assertEqual(self.reviews, 1)
        self.assertEqual(set(self.logins), {"student"})

    def test_unknown_misclassified_stops_before_review(self):
        self.job["questions"][-1]["question"]["outcome"] = "incorrect"
        with self.assertRaisesRegex(ValueError, "判定"):
            case.run()
        self.assertEqual(self.logins, ["student"])

    def test_wrong_crop_prevents_review(self):
        cross = next(view["question"] for view in self.job["questions"] if UUID(view["question"]["id"]).int == 13)
        cross["regions"][0]["y1"] = 0.9
        with self.assertRaisesRegex(ValueError, "原卷像素"):
            case.run()
        self.assertFalse(self.confirmed)
