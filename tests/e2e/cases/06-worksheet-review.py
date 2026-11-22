"""Run the two-page worksheet through the learner and teacher Portal APIs."""
import hashlib
import io
import json
import math
import os
import sys
import time
from pathlib import Path
from urllib.parse import urlsplit
from uuid import UUID

import requests
from PIL import Image

E2E = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(E2E))
from lib.textbook_audio import _file

FIXTURE = E2E / "fixtures/worksheet-review"
OUTCOMES = {"11": "incorrect", "12": "correct", "13": "incorrect", "14": "unknown"}
ROOT_CAUSE = "长方形周长应取两条不同边长之和的两倍。"
PRACTICE = {"studentAnswer": "22 cm", "isCorrect": True, "comments": "两页合成试卷验收"}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def login(base, account):
    url = urlsplit(base)
    require(url.hostname and not url.username and not url.password and not url.query and not url.fragment
            and (url.scheme == "https" or (url.scheme == "http" and url.hostname in ("127.0.0.1", "::1"))),
            "门户地址需要 HTTPS 或本机回环 HTTP")
    session = requests.Session()
    session.trust_env = False
    payload = request(session, base, "/api/auth/password-login", method="POST",
                      json={"username": account["username"], "password": account["secret"]})
    require(payload.get("accessToken"), "门户登录未返回会话")
    session.headers["Authorization"] = "Bearer " + payload["accessToken"]
    return session, payload


def request(session, base, path, *, method="GET", image=False, **kwargs):
    res = session.request(method, base.rstrip("/") + path, timeout=(8, 45), allow_redirects=False, **kwargs)
    require(200 <= res.status_code < 300, f"{method} {path} 返回 HTTP {res.status_code}")
    if image:
        require(res.headers.get("Content-Type", "").split(";")[0] == "image/png", "图片类型不匹配")
        return res.content
    payload = res.json()
    require(payload.get("success") is True, f"{method} {path} 业务请求失败")
    return payload


def check_questions(job):
    questions = {v["question"]["questionNumber"]: v for v in job["questions"]}
    actual = {n: v["question"]["outcome"] for n, v in questions.items()}
    require(len(job["questions"]) == len(OUTCOMES) and actual == OUTCOMES,
            f"题号或判定与样本不符，实际得到 {actual}")
    wrong = [v["itemId"] for n, v in questions.items() if OUTCOMES[n] == "incorrect"]
    require(all(wrong) and len(set(wrong)) == 2, "两道错题应分别建档")
    require(all(not v["itemDeleted"] and (bool(v["itemId"]) == (OUTCOMES[n] == "incorrect"))
                for n, v in questions.items()), "答对或无法判断的题不应建错题档案")
    return questions


def check_crop(page, crop, region):
    with Image.open(io.BytesIO(page)) as original, Image.open(io.BytesIO(crop)) as shown:
        w, h = original.size
        require(0 <= region["x0"] < region["x1"] <= 1 and 0 <= region["y0"] < region["y1"] <= 1,
                "裁图范围超出原图")
        box = (math.floor(region["x0"] * w), math.floor(region["y0"] * h),
               math.ceil(region["x1"] * w), math.ceil(region["y1"] * h))
        expected = original.crop(box).convert("RGB")
        require(shown.size == expected.size and shown.convert("RGB").tobytes() == expected.tobytes(),
                "教师裁图与原卷像素不一致")


def run():
    filename = os.environ.get("E2E_WORKSHEET_ACCOUNTS_FILE")
    require(filename, "缺少专用测试账号文件 E2E_WORKSHEET_ACCOUNTS_FILE")
    accounts = json.loads(_file(filename, private=True).read_bytes())
    student = str(UUID(accounts["student"]["studentId"]))
    user_url, teacher_url = os.environ["E2E_USER_URL"], os.environ["E2E_TEACHER_URL"]
    learner, identity = login(user_url, accounts["accounts"]["student"])
    require(student in [s["id"] for s in identity["students"]], "账号未绑定指定测试学生")
    params = {"studentId": student}
    path = "/api/emenda/extractions"
    require(request(learner, user_url, "/api/emenda/options")["data"]["canUpload"], "学生端未启用拆题")
    pages = [(FIXTURE / f"worksheet-page-{i}.png").read_bytes() for i in (1, 2)]
    fingerprint = hashlib.sha256(student.encode() + b"".join(hashlib.sha256(p).digest() for p in pages))
    files = [("images", (f"page-{i}.png", p, "image/png")) for i, p in enumerate(pages, start=1)]
    admitted = request(learner, user_url, path, method="POST",
                       data={**params, "sourceKey": "qa-" + fingerprint.hexdigest()[:48]}, files=files)["data"]
    job_path = path + "/" + str(UUID(admitted["id"]))
    deadline = time.monotonic() + 900
    while True:
        job = request(learner, user_url, job_path, params=params)["data"]
        require(job["studentId"] == student and job["id"] == admitted["id"], "任务归属或标识不匹配")
        if job["status"] == "Succeeded":
            break
        require(job["status"] != "Failed", "拆题任务失败")
        require(time.monotonic() < deadline, "等待拆题超时，可用同一份样本续跑")
        time.sleep(4)
    questions = check_questions(job)
    source_ids = [s["id"] for s in job["sources"]]
    require(len(set(source_ids)) == 2 and len(source_ids) == 2, "任务应保存两张不同的原图")
    for sid, page in zip(source_ids, pages):
        require(request(learner, user_url, job_path + "/sources/" + str(UUID(sid)), image=True, params=params) == page,
                "提交与回读的原图不一致")
    cross = questions["13"]
    regions = cross["question"]["regions"]
    require([r["sourceId"] for r in regions] == source_ids and
            [c["sourceId"] for c in cross["images"]] == source_ids, "第 13 题应按页序合并两张裁图")
    qpath = job_path + "/questions/" + str(UUID(cross["question"]["id"]))
    other_path = job_path + "/questions/" + str(UUID(questions["11"]["question"]["id"])) + "/mistake"
    require(request(learner, user_url, other_path, params=params)["data"]["reviewStatus"] == 1, "第 11 题应保持待审核")
    print("通过：学生上传、原图回读、四道题判定与跨页分组", flush=True)

    teacher, _ = login(teacher_url, accounts["accounts"]["teacher"])
    require(request(teacher, teacher_url, "/api/emenda/options")["data"]["canReview"], "教师未取得审核权限")
    inspected = request(teacher, teacher_url, job_path, params=params)["data"]
    require(inspected["version"] == job["version"] and cross in inspected["questions"], "教师看到的题目或版本不一致")
    for i, (region, page) in enumerate(zip(regions, pages)):
        # Points on Q13's printed prompt and student answer on the two fixture pages.
        x, y = ((0.25, 0.672), (0.25, 0.345))[i]
        require(region["x0"] <= x <= region["x1"] and region["y0"] <= y <= region["y1"],
                "第 13 题裁图缺少题干或卷面答案")
        image_path = f"{qpath}/images/{inspected['version']}/{i}"
        check_crop(page, request(teacher, teacher_url, image_path, image=True, params=params), region)
    item = request(teacher, teacher_url, qpath + "/mistake", params=params)["data"]
    if item["reviewStatus"] == 1:
        request(teacher, teacher_url, qpath + "/review", method="POST", params=params,
                json={"expectedVersion": inspected["version"], "reviewStatus": 2, "rootCause": ROOT_CAUSE})
    confirmed = request(learner, user_url, qpath + "/mistake", params=params)["data"]
    require(confirmed["reviewStatus"] == 2 and confirmed["rootCause"] == ROOT_CAUSE, "学生未读到本次审核结果")
    history_path = qpath + "/practices"
    history = request(learner, user_url, history_path, params=params)["data"]
    if not history:
        request(learner, user_url, history_path, method="POST", params=params, json=PRACTICE)
    fresh, _ = login(user_url, accounts["accounts"]["student"])
    history = request(fresh, user_url, history_path, params=params)["data"]
    require(len(history) == 1 and all(history[0].get(k) == v for k, v in PRACTICE.items()),
            "重新登录后应读到且只读到一条预期的订正记录")
    require(request(fresh, user_url, other_path, params=params)["data"]["reviewStatus"] == 1, "审核误更新了第 11 题")
    print("通过：教师核对两张裁图并确认，学生重新登录后读到订正")


if __name__ == "__main__":
    try:
        run()
    except (KeyError, ValueError, RuntimeError, OSError) as exc:
        print(f"验收中止：{exc}", file=sys.stderr)
        sys.exit(1)
