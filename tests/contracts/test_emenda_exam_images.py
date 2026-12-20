"""Offline regression tests for manually reviewed exam imports."""
import hashlib
import sys
import unittest
import uuid
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "script" / "ops"))
from emenda_exam_images import exam_page, picture_target, question_image, validate_review


def sha(data):
    return hashlib.sha256(data).hexdigest()


class ReviewImages(unittest.TestCase):
    def setUp(self):
        self.student = "11111111-2222-3333-4444-555555555555"
        self.exam = uuid.UUID("abcdef01-0000-0000-0000-000000000000")
        self.job, self.request = uuid.UUID(int=2), uuid.UUID(int=3)
        page_data, picture_data = b"sample jpeg", b"sample png"
        source_id = str(uuid.UUID(int=1))
        page, path = exam_page(self.student, self.exam, sha(page_data), "image/jpeg")
        self.pages = [page]
        self.archived_pages = [(page, sha(page_data))]
        self.sources = [dict(id=source_id, path=path, contentType="image/jpeg",
                             sha256=sha(page_data), length=len(page_data))]
        self.hashes = {source_id: sha(page_data)}
        self.regions = [dict(sourceId=source_id, y1=1.0, y0=0.125, x0=0.0, x1=0.75)]
        picture = self.path()
        image = dict(path=picture, sha256=sha(picture_data), length=len(picture_data))
        self.questions = [dict(itemId="item", question=dict(id="q", regions=self.regions),
                               primaryImage=image)]
        self.retained = dict(image, contentType="image/png")
        self.items = {"item": ([dict(sourceImagePath=picture)], dict(images=[dict(path=picture)]),
                               dict(jobId=str(self.job), questionId="q", retainedFiles=[self.retained]))}
        self.files = [(picture, picture_target(self.student, picture), sha(picture_data), picture_data)]

    def path(self):
        return question_image(self.job, self.request, self.regions, self.hashes, sha(b"sample png"))

    def validate(self):
        validate_review(self.student, self.exam, self.job, self.request, self.pages,
                        self.sources, self.questions, self.items, self.files, archived_pages=self.archived_pages)

    def test_dotnet_guid_and_picture_key(self):
        # Independent .NET Guid(byte[]) and compact JSON vectors.
        self.assertEqual(self.pages[0].hex, "7c7648d467f891d52439c993d5f962fd")
        self.assertEqual(self.sources[0]["path"],
                         "emenda/exam-papers/ccf66f665baa073cfeaa3a95d3a4bd2c/ab/"
                         "abcdef01000000000000000000000000/7c7648d467f891d52439c993d5f962fd.jpg")
        key = "9d2c8456769645e27a0f08c451386afeee694a51eb16cedb826d77c4ff59a621"
        self.assertEqual(self.path(), f"mistakes/extractions/{self.job.hex}/versions/"
                         f"{self.request.hex}/{key}-{sha(b'sample png')}.png")
        self.validate()

    def test_rejects_exam_scoped_page_id_even_with_matching_filename(self):
        src = self.sources[0]
        wrong = uuid.uuid5(self.exam, "graded-page:1:" + src["sha256"])
        src["path"] = src["path"].replace(self.pages[0].hex, wrong.hex)
        self.pages[0] = wrong
        self.archived_pages = [(wrong, src["sha256"])]
        with self.assertRaisesRegex(ValueError, "page reference"):
            self.validate()

    def test_rejects_question_uuid_even_when_all_references_agree(self):
        view = self.questions[0]
        regions, content, detail = self.items["item"]
        wrong = self.path().rsplit("/", 1)[0] + "/" + uuid.UUID(int=4).hex + "-" + self.retained["sha256"] + ".png"
        view["primaryImage"]["path"] = regions[0]["sourceImagePath"] = wrong
        self.retained["path"] = content["images"][0]["path"] = wrong
        with self.assertRaisesRegex(ValueError, "picture reference"):
            self.validate()

    def test_rejects_stale_retained_original(self):
        self.retained["path"] = "old.png"
        with self.assertRaisesRegex(ValueError, "picture reference"):
            self.validate()

    def test_rejects_bytes_changed_after_registration(self):
        self.files[0] = (*self.files[0][:3], b"sample bad")
        with self.assertRaisesRegex(ValueError, "bytes"):
            self.validate()

    def test_rejects_even_canonical_replacement_with_burned_in_grading(self):
        sha_marked = sha(b"marked jpeg")
        page, path = exam_page(self.student, self.exam, sha_marked, "image/jpeg")
        self.pages[0] = page
        self.sources[0].update(path=path, sha256=sha_marked)
        with self.assertRaisesRegex(ValueError, "Archive originals changed"):
            self.validate()

    def test_rejects_writing_an_original_alongside_the_crops(self):
        src = self.sources[0]
        self.files.append((src["path"], src["path"], src["sha256"], b"sample jpeg"))
        with self.assertRaisesRegex(ValueError, "registration"):
            self.validate()

    def test_multi_page_order_and_source_digest_affect_key(self):
        other = str(uuid.UUID(int=5))
        self.regions.append(dict(self.regions[0], sourceId=other))
        with self.assertRaisesRegex(ValueError, "outside"):
            self.path()
        self.hashes[other] = sha(b"second")
        key = self.path()
        self.regions.reverse()
        self.assertNotEqual(key, self.path())
        self.regions.reverse()
        self.hashes[other] = sha(b"changed")
        self.assertNotEqual(key, self.path())


if __name__ == "__main__":
    unittest.main()
