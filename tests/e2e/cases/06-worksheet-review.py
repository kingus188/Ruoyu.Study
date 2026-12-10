"""Run the two-page worksheet through the learner Portal API."""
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
    questions = job["questions"]
    wrong = [v for v in questions if v["question"]["outcome"] == "incorrect"]
    uncertain = [v for v in questions if v["question"]["outcome"] == "unknown"]
    require(job["summary"]["total"] == 4 and len(questions) == 3 and len(wrong) == 2 and len(uncertain) == 1,
            "样本应有四题，两题判错，一题判定不明")
    ids = [v["itemId"] for v in questions if not v["itemDeleted"]]
    require(all(ids) and len(set(ids)) == len(ids) == 3, "错题应分别建档")
    cross = [v for v in wrong if len({r["sourceId"] for r in v["question"]["regions"]}) == 2]
    require(len(cross) == 1, "应有一道跨页错题")
    return cross[0], next(v for v in wrong if v is not cross[0])


def check_crop(page, crop, region):
    with Image.open(io.BytesIO(page)) as original, Image.open(io.BytesIO(crop)) as shown:
        w, h = original.size
        require(0 <= region["x0"] < region["x1"] <= 1 and 0 <= region["y0"] < region["y1"] <= 1,
                "裁图范围超出原图")
        box = (math.floor(region["x0"] * w), math.floor(region["y0"] * h),
               math.ceil(region["x1"] * w), math.ceil(region["y1"] * h))
        expected = original.crop(box).convert("RGB")
        require(shown.size == expected.size and shown.convert("RGB").tobytes() == expected.tobytes(),
                "学生裁图与原卷像素不一致")


def run():
    filename = os.environ.get("E2E_WORKSHEET_ACCOUNTS_FILE")
    require(filename, "缺少专用测试账号文件 E2E_WORKSHEET_ACCOUNTS_FILE")
    accounts = json.loads(_file(filename, private=True).read_bytes())
    student = str(UUID(accounts["student"]["studentId"]))
    user_url = os.environ["E2E_USER_URL"]
    learner, identity = login(user_url, accounts["accounts"]["student"])
    require(student in [s["id"] for s in identity["students"]], "账号未绑定指定测试学生")
    params = {"studentId": student}
    path = "/api/emenda/extractions"
    require(request(learner, user_url, "/api/emenda/options")["data"]["canUpload"], "学生端未启用拆题")
    pages = [(FIXTURE / f"worksheet-page-{i}.png").read_bytes() for i in (1, 2)]
    files = [("images", (f"page-{i}.png", p, "image/png")) for i, p in enumerate(pages, start=1)]
    admitted = request(learner, user_url, path, method="POST",
                       data=params, files=files)["data"]
    job_path = path + "/" + str(UUID(admitted["id"]))
    # New uploads wait in AwaitingStart until the learner starts analysis; a replayed sample may already be running or done.
    if admitted["status"] == "AwaitingStart":
        require(request(learner, user_url, "/api/emenda/options")["data"].get("canStart"), "学生端未开放开始分析")
        started = request(learner, user_url, job_path + "/start", method="POST", params=params)["data"]
        require(started["id"] == admitted["id"] and started["status"] in ("Queued", "Running", "Succeeded"),
                "开始分析未受理")
    deadline = time.monotonic() + 900
    while True:
        # The detail route returns 409 while a task is queued or running, so poll the upload list instead.
        rows = request(learner, user_url, path, params={**params, "page": 1})["data"]
        row = next((r for r in rows if r["id"] == admitted["id"]), None)
        require(row is not None, "上传记录列表中找不到该任务")
        require(row["status"] != "AwaitingStart", "开始分析后任务仍在等待")
        if row["status"] == "Succeeded" and row.get("reanalysisStatus") not in ("Queued", "Running"):
            break
        require(row["status"] != "Failed", "拆题任务失败")
        require(time.monotonic() < deadline, "等待拆题超时，可用同一份样本续跑")
        time.sleep(4)
    job = request(learner, user_url, job_path, params=params)["data"]
    require(job["studentId"] == student and job["id"] == admitted["id"], "任务归属或标识不匹配")
    cross, other = check_questions(job)
    source_ids = [s["id"] for s in job["sources"]]
    require(len(set(source_ids)) == 2 and len(source_ids) == 2, "任务应保存两张不同的原图")
    for sid, page in zip(source_ids, pages):
        require(request(learner, user_url, job_path + "/sources/" + str(UUID(sid)), image=True, params=params) == page,
                "提交与回读的原图不一致")
    regions = cross["question"]["regions"]
    require([r["sourceId"] for r in regions] == source_ids and
            [c["sourceId"] for c in cross["images"]] == source_ids, "第 13 题应按页序合并两张裁图")
    qpath = job_path + "/questions/" + str(UUID(cross["question"]["id"]))
    other_path = job_path + "/questions/" + str(UUID(other["question"]["id"])) + "/mistake"
    require(request(learner, user_url, other_path, params=params)["data"]["reviewStatus"] == 1, "第 11 题应保持待审核")
    print("通过：学生上传、原图回读、四道题判定与跨页分组", flush=True)

    require(request(learner, user_url, "/api/emenda/options")["data"]["canReview"], "学生未取得审核权限")
    inspected = request(learner, user_url, job_path, params=params)["data"]
    require(inspected["version"] == job["version"] and cross in inspected["questions"], "学生看到的题目或版本不一致")
    for i, (region, page) in enumerate(zip(regions, pages)):
        # Points on Q13's printed prompt and student answer on the two fixture pages.
        x, y = ((0.25, 0.672), (0.25, 0.345))[i]
        require(region["x0"] <= x <= region["x1"] and region["y0"] <= y <= region["y1"],
                "第 13 题裁图缺少题干或卷面答案")
        image_path = f"{qpath}/images/{inspected['version']}/{i}"
        check_crop(page, request(learner, user_url, image_path, image=True, params=params), region)
    item = request(learner, user_url, qpath + "/mistake", params=params)["data"]
    if item["reviewStatus"] == 1:
        request(learner, user_url, qpath + "/review", method="POST", params=params,
                json={"expectedVersion": inspected["version"], "reviewStatus": 2})
    confirmed = request(learner, user_url, qpath + "/mistake", params=params)["data"]
    require(confirmed["reviewStatus"] == 2 and confirmed["rootCause"] == item["rootCause"], "学生未读到本次审核结果")
    fresh, _ = login(user_url, accounts["accounts"]["student"])
    require(request(fresh, user_url, qpath + "/mistake", params=params)["data"]["rootCause"] == item["rootCause"], "错因未保留")
    require(request(fresh, user_url, other_path, params=params)["data"]["reviewStatus"] == 1, "审核误更新了第 11 题")
    print("通过：学生核对两张裁图并确认，学生重新登录后读到已确认的错因")


if __name__ == "__main__":
    try:
        run()
    except (KeyError, ValueError, RuntimeError, OSError) as exc:
        print(f"验收中止：{exc}", file=sys.stderr)
        sys.exit(1)
