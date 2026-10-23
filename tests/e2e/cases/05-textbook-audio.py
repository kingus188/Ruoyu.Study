#!/usr/bin/env python3
"""Run the real, explicitly configured Doctheca-import-to-student browser case."""
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from lib.textbook_audio import InputError, load_fixture


def main():
    filename = os.environ.get("E2E_TEXTBOOK_FIXTURE_FILE", "")
    try:
        load_fixture(filename)
    except (InputError, ValueError, OSError) as error:
        code = str(error) if isinstance(error, InputError) else "invalid_input"
        print("FAIL textbook_audio_input " + code, file=sys.stderr)
        return 2
    script = Path(__file__).resolve().parents[1] / "textbook-audio.browser.cjs"
    # The browser runtime must trust the deployment CA normally. No bypass flag
    # or replacement HTTP/identity/media server is accepted by this entry.
    return subprocess.run([os.environ.get("E2E_NODE", "node"), str(script)], check=False).returncode


if __name__ == "__main__":
    raise SystemExit(main())
