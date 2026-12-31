"""Check the shared desktop and Python dictionaries without fetching media."""

from collections import Counter
import json
from pathlib import Path
import re
from string import Formatter
import sys

src = Path(__file__).resolve().parents[1] / "src"
sys.path.insert(0, str(src))
import localize  # noqa: E402


def unique(pairs):
    result = dict(pairs)
    assert len(pairs) == len(result), "Duplicate translation key"
    return result


def fields(message):
    return Counter(
        slot for _, slot, _, _ in Formatter().parse(message) if slot is not None
    )


def check():
    docs = {
        file.stem: json.loads(
            file.read_text(encoding="utf-8"), object_pairs_hook=unique
        )
        for file in (src / "locales").glob("*.json")
    }
    assert set(docs) == set(localize.LANGUAGES)
    reference = docs["zh-CN"]
    used = set()
    for file in [*src.glob("*.cs"), *src.glob("*.py")]:
        text = file.read_text(encoding="utf-8")
        used.update(re.findall(r"""(?:Locale\.Text|tr)\(\s*['"]([\w.]+)['"]""", text))
        for key in reference:
            if ('"' + key + '"') in text or ("'" + key + "'") in text:
                used.add(key)
    assert used == set(reference), used.symmetric_difference(reference)
    for code, messages in docs.items():
        assert messages.keys() == reference.keys(), (
            code,
            messages.keys() ^ reference.keys(),
        )
        localize.select(code)
        for key, message in messages.items():
            assert isinstance(message, str) and message.strip(), (code, key)
            assert fields(message) == fields(reference[key]), (code, key)
            assert localize.tr(key, *range(3)) == message.format(*range(3))
            if code == "en":
                assert not re.search(r"[\u4e00-\u9fff]", message), key
        print(f"{code}: {len(messages)} messages OK")
    for code in ("unsupported", None, ""):
        localize.select(code)
        assert localize.tr("nav.settings") == "设置"
    assert localize.tr("unavailable.key") == "unavailable.key"


if __name__ == "__main__":
    check()
