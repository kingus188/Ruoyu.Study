#!/usr/bin/env python3
"""Verify this upload's retained source and durable review result."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[3]))
from tests.e2e.lib.worker import WorkerClient, WorkerError, run_case


def main(client=None) -> int:
    try:
        client = client or WorkerClient()
        run_case(client, ['test_image.png', 'test_image_1.png', 'test_image_2.png'], rejected=False)
        print("PASS: 03-multi-image-review")
        return 0
    except WorkerError as exc:
        print(f"FAIL: 03-multi-image-review: {exc}", file=sys.stderr)
        return 1
    except Exception:
        print("FAIL: 03-multi-image-review: unexpected_response", file=sys.stderr)
        return 1
    finally:
        if client is not None:
            client.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
