"""Run one isolated worker with loopback traffic excluded from system proxies."""

import json
import os
from pathlib import Path
import subprocess
import sys

WORKER_DIR = Path(__file__).resolve().parents[2] / "src" / "worker"
WORKER_COMMAND = [
    sys.executable,
    "-I",
    "-B",
    "-X",
    "utf8",
    "-u",
    str(WORKER_DIR / "worker.py"),
]


def worker_env():
    env = {k: v for k, v in os.environ.items() if not k.lower().endswith("_proxy")}
    env["NO_PROXY"] = "127.0.0.1"
    return env


def run_worker(job, *, success=True, timeout=60):
    process = subprocess.run(
        WORKER_COMMAND,
        input=json.dumps(job).encode() + b"\n",
        stdout=subprocess.PIPE,
        env=worker_env(),
        timeout=timeout,
    )
    events = [json.loads(raw) for raw in process.stdout.splitlines()]
    if not events or (process.returncode == 0) != success:
        raise AssertionError(f"Worker exited with {process.returncode}: {events[-4:]}")
    return events
