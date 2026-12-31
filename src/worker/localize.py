"""Shared UI and worker messages. A worker handles one job per process."""

import json
from pathlib import Path

DEFAULT = "zh-CN"
LANGUAGES = (DEFAULT, "zh-TW", "en")
_root = Path(__file__).resolve().parent
# Deployed workers receive a flat set of embedded resources.
_directory = _root if (_root / "zh-CN.json").is_file() else _root.parent / "locales"


def _load(code):
    return json.loads((_directory / (code + ".json")).read_text(encoding="utf-8"))


_fallback = _load(DEFAULT)
_active = _fallback


def select(code):
    global _active
    _active = _load(code) if code in LANGUAGES and code != DEFAULT else _fallback


def tr(key, *args):
    value = _active.get(key, _fallback.get(key, key))
    return value.format(*args) if args else value
