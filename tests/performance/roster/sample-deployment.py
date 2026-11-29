"""Sample the authenticated teacher roster and print aggregate measurements."""
import argparse
from collections import Counter
from hashlib import sha256
import ipaddress
import json
from math import ceil
import os
from time import perf_counter_ns
from urllib.error import HTTPError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener


class NoRedirects(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def sample(url, token, size, trials):
    endpoint = urlsplit(url)
    try:
        local = ipaddress.ip_address(endpoint.hostname or "").is_loopback
    except ValueError:
        local = endpoint.hostname == "localhost"
    if endpoint.scheme != "https" and not (local and endpoint.scheme == "http"):
        raise ValueError("Use an HTTPS teacher endpoint or an HTTP loopback tunnel.")
    request = Request(url, headers={"Authorization": "Bearer " + token, "Accept": "application/json"})
    client = build_opener(NoRedirects())
    times, digests, statuses = [], set(), Counter()
    partial = 0
    for index in range(4 + trials):
        start = perf_counter_ns()
        try:
            with client.open(request, timeout=60) as response:
                body = response.read()
                status = response.status
        except HTTPError as error:
            with error:
                status = error.code
            raise ValueError(f"Teacher API returned HTTP {status} on request {index + 1}.") from None
        elapsed = (perf_counter_ns() - start) / 1e6
        result = json.loads(body)
        rows = result["data"]["students"]
        if result["success"] is not True or len(rows) != size:
            raise ValueError("Response did not match the expected teacher and class size.")
        if index < 4:
            continue
        times.append(elapsed)
        statuses[status] += 1
        partial += any(not r["available"] or r.get("checkIns") is None or r.get("errorProne") is None
                       or (r.get("plan") is not None and r.get("progress") is None) for r in rows)
        canonical = json.dumps(result, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
        digests.add(sha256(canonical.encode()).hexdigest())
    times.sort()
    return dict(students=size, samples=len(times), statuses=dict(statuses), partial_responses=partial,
                p50_ms=round(times[ceil(len(times) * .50) - 1], 2),
                p95_ms=round(times[ceil(len(times) * .95) - 1], 2),
                response_digests=sorted(digests))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", required=True, help="Full teacher vocabulary roster GET URL")
    parser.add_argument("--size", required=True, type=int, choices=[4, 30])
    parser.add_argument("--samples", default=20, type=int)
    args = parser.parse_args()
    token = os.environ.get("ST05_TEACHER_TOKEN")
    if not token or args.samples < 1:
        parser.error("Set ST05_TEACHER_TOKEN and choose a positive sample count.")
    try:
        print(json.dumps(sample(args.url, token, args.size, args.samples), indent=2))
    except (OSError, ValueError, KeyError, TypeError) as error:
        parser.exit(1, f"{error}\n")
